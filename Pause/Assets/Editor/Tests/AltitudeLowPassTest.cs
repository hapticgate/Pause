using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE LOW PASS (docs/altitude-change.md): what happens down low between the dive and the climb -- the ground cannons and
// their barrage, the dogfighting elites and their shadows, the score bonus and its HUD tag, the star dust shower, the ship's
// barrel roll, safe roll and ground shadow, the dust vacuum and the achievements. (The pass's timing and the ground plane are
// AltitudeChangeTest; the two low bosses are LowBossTest.)
//
//   Cannons     18 types, 3 per planet world, each with its art; the shell's size, its hit window (only at full size), its
//               landing marker (only the last MarkerSeconds); the muzzle GLINT and the slight LEAD; the salvo shapes and
//               their cadence (ShotGap). FAIRNESS: on 1080x1920, 1080x2520 and 2400x1080, at loop factors 1 and 20, a pilot
//               who walks to the safe lane is never hit -- by one salvo of any type from any start, and by a whole minute of
//               THE BARRAGE (overlapping salvos, spells, the ramp) on every world; the budget's drop rate stays low; the
//               pool is never full; firing allocates nothing; a PAUSE holds every shell and every pending boom and nothing
//               is replayed; placed cannons stand on their ground class, on no keep-out, no prop, claimed on the planner,
//               and are drawn at root + k x their ground place at every zoom, readable by contrast (outline, rim, beacon).
//   Gun ground  every world and variant whose story names its gun ground (GunGround: Ember's overlays.json, every other
//               world's guns.json): every disc has room for a cannon on firm ground (its whole footprint on its story
//               ground or land, never water, clear of the live props); on a gun-ground-only world the cannons stand on
//               the discs and nowhere else, and the seeding is replayed over the whole loop: 2+ cannons on every pass.
//   Real path   with no input override: a real WorldManager's level clock (and DESCENT RUSH once, through
//               WorldManager.DevSetLevelClock) brings every planet's pass, and the cannons are there -- placed, faded in,
//               in view, drawn over the backdrop and under the veil, outlined, beaconed, firing, in the pass report.
//   Wrecks      every pilot kill with a live cannon on screen goes down onto the nearest one (from anywhere on screen), and
//               reads: 1.6 s in the air, shrinking, spinning, burning, smoking, curving in; the cannon it hits is charred,
//               askew, scorched, smoking, and never fires or turns again; no cannon on screen: open ground; a shell's, a
//               rail's or a crash's kill brings no wreck; a fall allocates nothing. WreckOdds: the old rule's rate against the
//               new one's over the real pass with its dogfight ([LOWPASS] ODDS).
//   Booms       the muzzle flash at once, the boom AltitudeTuning.BoomDelay later; a PAUSE holds the pending booms.
//   Score       x1.5 on what the pilot earns down low, not on the boss / world bonuses; off outside the pass; the HUD tag.
//   Dust        the shower (LowDustRate) over a real pass adds 10-15% to a planet's star dust (under 20% on a low boss world).
//   Shadows     every way in of a dogfight elite casts its ground shadow a beat before the elite is on the board.
//   Dogfight    only elites, at most 2 at once and 5 a pass; they break off and re-engage; no elite attack starts while a
//               spell of cannon fire is under way (COMBINED FAIRNESS) and the lane walker survives the cannons with the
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
    // THE PILOT of the fairness checks: the budget's own walker -- it walks to SafeX with the budget's berth (the ship's
    // radius + BudgetMargin + the walker's .04) at the budget's speed, and nothing else
    const float PilotSpeed = GroundCannonTuning.BudgetSpeed, FastPilot = 5.5f;
    const float PilotPad = GroundCannonTuning.ShipRadius + GroundCannonTuning.BudgetMargin + .04f;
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
            AltitudeSpeed.Enabled = false;   // (the geometry checks fly the ground at this suite's own speed; RealPlayPath turns it on)
            AltitudeChange.InputOverride = () => new AltitudeInput { live = live, levelClock = clock, secondsLeft = secondsLeft, forceClimb = forceClimb, bossNear = bossNear, bossRunning = bossRunning };
            AltitudeChange.BannerOverride = s => { };
            Catalogue();
            ShellMath();
            Aim();
            Fairness();
            Barrage();
            FiringAllocatesNothing();
            Grounded();
            Contrast();
            DescentRush();
            PauseHoldsShells();
            WarmAndPause();
            foreach (string w in Planets) Placement(w);
            foreach (string w in Planets) GunGroundAll(w);
            RingCentred("Tide", 1); RingCentred("Tide", 3); RingCentred("Frost", 1);
            DelayedBoom();
            TurretTracking("Tide");
            KeepsFiring("Tide", 1);
            if (TestHarness.FullLane) { KeepsFiring("Tide", 4); KeepsFiring("Frost", 1); }
            WreckCrash("Tide");
            WreckChance("Tide"); WreckChance("Ember");
            WreckOdds("Ember"); WreckOdds("Tide");
            if (TestHarness.FullLane) { WreckCrash("Ember"); WreckOdds("Frost"); WreckOdds("Verdant"); WreckOdds("Storm"); WreckOdds("Desert"); }
            if (TestHarness.FullLane) { TurretTracking("Ember"); TurretTracking("Verdant"); }
            RealPlayPath();
            ScoreBonus();
            DustShower();
            Roll();
            ShipShadow();
            Vacuum();
            Dogfight("Ember");
            if (TestHarness.FullLane) { Dogfight("Frost"); Dogfight("Storm"); }
            Achievements3();
        }
        finally
        {
            GroundCannons.CannonKillChanceOverride = null;
            AltitudeChange.InputOverride = null;
            AltitudeSpeed.Enabled = true;
            AltitudeChange.PlayOverride = false;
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

    // EVERY CANNON KEEPS ITS TURN (playtest 2026-12-01, Tide v1's Hollin Bank: "one of the cannons stopped firing" -- an intact stack
    // gun mid-band, silent for the rest of its time in view). Over a whole pass with the ship sweeping the lane, Gale Wings gusts
    // bursting the shells in the air every GustEvery, a wreck brought down on one cannon and a PAUSE: whenever a cannon's glint
    // begins, every other live cannon standing in the firing band is passed over once -- and none is passed over more than Pool - 1
    // times in a row (a round: each fires once before any fires again; a newcomer to the band goes first); every one that stood in the
    // band for MinBandSeconds of hostile fire fired; the guns fire on after the gusts, the wreck and the pause.
    const float GustEvery = 2.5f, MinBandSeconds = 2f;
    static void KeepsFiring(string world, int variant)
    {
        string tag = world + " v" + variant;
        var wb = Fresh(world, variant);
        var set = wb.Current;
        GroundCannons.ResetCounters();
        GroundCannons.AllowOverride = () => true;
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + .3f);
        bool hostile = AltitudeChange.Hostile;
        var skipped = new Dictionary<string, int>();
        var bandTime = new Dictionary<string, float>();
        var fired = new Dictionary<string, int>();
        var names = new Dictionary<string, string>();
        int worstSkip = 0, worstRoom = 0, charges = GroundCannons.Charges, gusted = 0, wrecks = GroundCannons.CannonsWrecked;
        string worstWho = "";
        float t = 0f, gustIn = GustEvery;
        var band = new List<string>();
        var slotId = new string[GroundCannonTuning.Pool];
        System.Action each = () =>
        {
            t += Dt * Time.timeScale;
            pilot.position = new Vector3(1.8f * Mathf.Sin(t * .8f), -3.2f + .4f * Mathf.Sin(t * .31f), 0f);
            if (Time.timeScale > 0f && (gustIn -= Dt) <= 0f) { gustIn += GustEvery; gusted += GroundCannons.GustSweep(new Vector2(0f, -6f), 30f, 30f, 89f); }
            float k = Mathf.Max(1f, set.GroundScale);
            band.Clear();
            for (int i = 0; i < GroundCannonTuning.Pool; i++)
            {
                slotId[i] = null;
                float x, rx, ry; double gy; Transform root; CannonDef d;
                if (!GroundCannons.CannonAt(i, out x, out gy, out rx, out ry, out root, out d) || GroundCannons.IsWrecked(i)) continue;
                string id = i + "@" + gy.ToString("0.000");
                slotId[i] = id; names[id] = d.name;
                float y = root.localPosition.y * k / set.HalfHeight;
                if (!AltitudeChange.Hostile || y < GroundCannonTuning.FireFromY || y > GroundCannonTuning.FireToY || !GroundCannons.FadedIn(i)) continue;
                band.Add(id);
                float bt; bandTime.TryGetValue(id, out bt); bandTime[id] = bt + Dt * Time.timeScale;
            }
            if (GroundCannons.Charges == charges) return;
            charges = GroundCannons.Charges;
            int s = GroundCannons.GlintingSlot;
            string who = s >= 0 ? slotId[s] : null;
            if (who == null) return;
            int f; fired.TryGetValue(who, out f); fired[who] = f + 1;
            skipped[who] = 0;
            foreach (var other in band)
            {
                if (other == who) continue;
                int n; skipped.TryGetValue(other, out n); skipped[other] = ++n;
                if (n > worstSkip) { worstSkip = n; worstRoom = band.Count - 1; worstWho = names[other] + " " + other; }
            }
        };
        StepLive(wb, 8f, each);
        // a wreck on one of them (the lowest on screen): the others carry on
        int pick = OnScreenCannon();
        Vector2 at = pick >= 0 ? GroundCannons.CannonPoint(pick) : Vector2.zero;
        if (pick >= 0) GroundCannons.CrashForTests(at + new Vector2(0f, .6f), Vector2.zero, 1.5f);
        StepLive(wb, 6f, each);
        // the PAUSE: held, then on again
        int beforePause = GroundCannons.Volleys;
        Time.timeScale = 0f;
        StepLive(wb, 3f, each);
        bool held = GroundCannons.Volleys == beforePause;
        Time.timeScale = 1f;
        StepLive(wb, 6f, each);
        int afterPause = GroundCannons.Volleys - beforePause;
        float rest = plan.climbAt - AltitudeTuning.WindDownSeconds - clock - .1f;
        if (rest > 0f) StepLive(wb, rest, each);
        GroundCannons.AllowOverride = null;
        int silent = 0; string firstSilent = "";
        foreach (var kv in bandTime)
        {
            int f; fired.TryGetValue(kv.Key, out f);
            if (kv.Value >= MinBandSeconds && f == 0) { silent++; if (firstSilent == "") firstSilent = " -- first: " + names[kv.Key] + " " + kv.Key + ", " + kv.Value.ToString("0.0") + " s in the band"; }
        }
        Check(tag + ": the pass turns hostile", hostile);
        Check(tag + ": every cannon keeps its turn -- the most times one was passed over while it stood in the firing band was " + worstSkip + " (" + worstWho + ") with " + worstRoom +
              " others in the band then (at most " + (GroundCannonTuning.Pool - 1) + ": a round), over " + fired.Count + " cannons that fired, " + GroundCannons.Volleys + " salvos",
              worstSkip <= GroundCannonTuning.Pool - 1 && fired.Count >= 2);
        Check(tag + ": every cannon that stood " + MinBandSeconds + " s or more in the band while hostile fired (" + silent + " silent of " + bandTime.Count + firstSilent + ")", silent == 0 && bandTime.Count >= 2);
        Check(tag + ": the guns fire on through Gale Wings gusts (" + gusted + " shells burst in the air), a wreck on one cannon (" + (GroundCannons.CannonsWrecked - wrecks) + ") and a PAUSE (held: " + held +
              "; " + afterPause + " salvos in the 6 s after it)", gusted > 0 && GroundCannons.CannonsWrecked > wrecks && held && afterPause >= 2);
    }

    // ------------------------------------------------------------------ the 18 --

    static void Catalogue()
    {
        Check("24 cannon types (18, and the gravity run's six)", GroundCannonTuning.All.Length == 28);   // (+ Spire's four, Desert's guns in Desert's art)
        var names = new HashSet<string>();
        foreach (string w in Planets)
        {
            Check(w + ": 4 cannon types", GroundCannonTuning.Count(w) == GroundCannonTuning.PerWorld && GroundCannonTuning.PerWorld == 4);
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
                Check(w + " " + d.name + (d.Tracks ? " (long gun)" : " (tube battery)") + ": a base 128, a turret strip " + GroundCannonTuning.TurretFrames + " x 192 (idle, hum, aim, charge, glint, fire, cool, wreck: the long barrel overhangs the base) drawn apart from it, the world's pad 192, shell strip 4 x 64, flash strip 3 x 96 (also the beacon and the glint)",
                      cannon != null && cannon.width == 128 && cannon.height == 128 && turret != null && turret.width == 192 * GroundCannonTuning.TurretFrames && turret.height == 192 &&
                      pad != null && pad.width == 192 && pad.height == 192 && shell != null && shell.width == 256 && shell.height == 64 &&
                      flash != null && flash.width == 288 && flash.height == 96);
                Check(w + " " + d.name + ": the old one-piece strip is gone", Resources.Load<Texture2D>(d.Art) == null);
                Check(w + " " + d.name + ": " + d.shells + " shells of radius " + d.radius + ", a quick flight of " + d.flight + " s (" + GroundCannonTuning.MinFlight + "..0.9: no balloon), a spacing, a ground class",
                      d.shells >= 3 && d.radius >= .3f && d.radius <= .7f && d.flight >= GroundCannonTuning.MinFlight && d.flight <= .9f + 1e-4f && d.spread > .3f && d.on != GroundClass.None);
            }
            Check(w + ": its four cannons fire four different patterns", patterns.Count == GroundCannonTuning.PerWorld);
            Check(w + ": " + trackers + " of them are long guns (2 or 3: the gravity run's gun is one), the rest tube batteries -- every turret turns after the ship either way", trackers >= 2 && trackers <= 3);
            Check(w + ": the art is complete", GroundCannons.ArtComplete(w));
        }
        Check("24 different names", names.Count == 24);
        Check("Space has no cannons", GroundCannonTuning.Count("Space") == 0);
        var reticle = Resources.Load<Texture2D>("Altitude/reticle");
        Check("the reticle strip (ring, landing disc: the faint landing marker of a shell's last " + GroundCannonTuning.MarkerSeconds + " s) is installed", reticle != null && reticle.width == 256 && reticle.height == 128);
        var afloat = Resources.Load<Texture2D>(GroundCannonTuning.For("Tide", 1).AfloatPadArt);
        Check("Tide's moored floating gun platform (the pad of a cannon that has to stand on water) is installed", afloat != null && afloat.width == 192 && afloat.height == 192);
        Check("a long gun's barrel reaches past its base (muzzle " + GroundCannonTuning.MuzzleOffset + " of the base's width from the pivot), a battery's tubes do not (" + GroundCannonTuning.BatteryMuzzleOffset + ")",
              GroundCannonTuning.MuzzleOffset > .5f && GroundCannonTuning.BatteryMuzzleOffset > .1f && GroundCannonTuning.BatteryMuzzleOffset < .5f);
        // the muzzle as measured on the art: the end of the idle cell the FIRE cell glows at (its mouths: the top of a long
        // gun's cell, the bottom of a battery's -- ArtUp), its last solid row from the cell's centre (the pivot), 128 px a cannon width
        int offTip = 0, offFacing = 0, offTubes = 0, tubesSeen = 0; string worstTip = "", worstTubes = "";
        foreach (var d in GroundCannonTuning.All)
        {
            string path = "Assets/Art/Resources/" + d.TurretArt + ".png";
            if (!File.Exists(path)) { offTip++; worstTip = d.name + " (no art)"; continue; }
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(path));
            int cell = tex.width / GroundCannonTuning.TurretFrames, top = -1, bottom = -1;
            float glowY = 0f, glowN = 0f;
            for (int y = 0; y < tex.height; y++)
                for (int x = 0; x < cell; x++)
                {
                    Color idle = tex.GetPixel(x, y), fire = tex.GetPixel(GroundCannonTuning.FrameFire * cell + x, y);
                    if (idle.a > .5f) { if (bottom < 0) bottom = y; top = y; }
                    if (Mathf.Abs(idle.r - fire.r) + Mathf.Abs(idle.g - fire.g) + Mathf.Abs(idle.b - fire.b) > .7f) { glowY += y; glowN++; }
                }
            float half = tex.height * .5f;
            // ITS TUBES: across its mouths' end, the columns its glint cell lights apart from its idle cell, in runs (a run a
            // mouth, runs 3 px or less apart one mouth); as many as CannonDef.Tubes, each where TubeX has it (within 3 px)
            int bandLo = d.ArtUp > 0f ? top - 19 : bottom, bandHi = d.ArtUp > 0f ? top : bottom + 14;
            int runs = 0, runStart = -1, lastLit = -99; float worstX = 0f;
            for (int x = 0; x <= cell; x++)
            {
                bool lit = false;
                for (int y = Mathf.Max(0, bandLo); x < cell && y <= Mathf.Min(tex.height - 1, bandHi) && !lit; y++)
                {
                    Color idle = tex.GetPixel(x, y), glint = tex.GetPixel(GroundCannonTuning.FrameGlint * cell + x, y);
                    lit = Mathf.Abs(idle.r - glint.r) + Mathf.Abs(idle.g - glint.g) + Mathf.Abs(idle.b - glint.b) > 150f / 255f;
                }
                if (lit) { if (runStart < 0 || x - lastLit > 3) { if (runStart >= 0) { worstX = Mathf.Max(worstX, TubeOff(d, runs, runStart, lastLit, cell)); runs++; } runStart = x; } lastLit = x; }
            }
            if (runStart >= 0) { worstX = Mathf.Max(worstX, TubeOff(d, runs, runStart, lastLit, cell)); runs++; }
            tubesSeen += runs;
            if (runs != d.Tubes || worstX > 3f / 128f) { offTubes++; worstTubes = d.name + ": " + runs + " mouths on the art, " + d.Tubes + " tubes (worst " + (worstX * 128f).ToString("0") + " px off)"; }
            Object.DestroyImmediate(tex);
            // (texture rows count up from the bottom)
            float tip = d.ArtUp > 0f ? (top + 1 - half) / 128f : (half - bottom) / 128f;
            if (glowN == 0f || (glowY / glowN - half) * d.ArtUp <= 0f) { offFacing++; worstTip = d.name + ": its fire frame glows at the other end"; }
            if (top < 0 || Mathf.Abs(tip - d.Muzzle) > 4f / 128f) { offTip++; worstTip = d.name + " art " + tip.ToString("0.00") + " vs " + d.Muzzle; }
        }
        Check("every cannon fires like its art: its tubes (CannonDef.Tubes) are the mouths its glint lights, counted and placed (TubeX) on the drawing -- " + tubesSeen + " mouths on " + GroundCannonTuning.All.Length + " types, " +
              offTubes + " off" + (offTubes > 0 ? ": " + worstTubes : "") + " (three on a triple battery, four on a quad, two on the Hail Battery, one on a long gun)",
              offTubes == 0 && GroundCannonTuning.For("Tide", 1).Tubes == 3 && GroundCannonTuning.For("Tide", 2).Tubes == 1 && GroundCannonTuning.For("Frost", 2).Tubes == 2 && GroundCannonTuning.For("Desert", 3).Tubes == 4);
        Check("every turret's muzzle (CannonDef.Muzzle) is its mouths' end of the art, within 4 px (" + offTip + " off), the end its fire frame glows at (ArtUp; " + offFacing + " facing the wrong way)" +
              (offTip + offFacing > 0 ? ": " + worstTip : ""), offTip == 0 && offFacing == 0);
        Check("the pilot's weapons never see a cannon or a shell: no ClearTarget, no IShipAttackTarget in the cannon code",
              !File.ReadAllText("Assets/Scripts/Worlds/Altitude/GroundCannons.cs").Contains("ClearTarget.Ensure") &&
              !TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Worlds/Altitude/GroundCannons.cs")).Contains("IShipAttackTarget"));
    }

    // How far mouth `k` (art columns a..b of a `cell`-wide cell) is from where TubeX has it, in cannon widths (99: no such tube).
    static float TubeOff(CannonDef d, int k, int a, int b, int cell)
    {
        if (k >= d.Tubes) return 99f;
        return Mathf.Abs(((a + b) * .5f - (cell * .5f - .5f)) / 128f - d.TubeX(k));
    }

    // ------------------------------------------------------------------ the shell --

    static void ShellMath()
    {
        float hitFrom = CannonVolley.HitFrom;
        Check("a shell starts tiny (" + CannonVolley.Scale(0f) + ") and arrives full size (" + CannonVolley.Scale(1f) + ")",
              Mathf.Approximately(CannonVolley.Scale(0f), GroundCannonTuning.StartScale) && Mathf.Approximately(CannonVolley.Scale(1f), 1f) && GroundCannonTuning.StartScale <= .15f);
        // PERSPECTIVE: its drawn size is 1 / its distance from the camera, the distance closing fast and easing in -- strictly
        // rising (monotonic), small early, and NO BALLOON at the end (user: "the cannons do get too big when they hit same
        // altitude as the ship"): its last tenth adds little, and its full drawn size is capped (DrawnSize)
        bool grows = true, perspective = true;
        float far = 1f / GroundCannonTuning.StartScale;
        for (float h = .01f; h <= 1f + 1e-4f; h += .01f)
        {
            float a = CannonVolley.Scale(h - .01f), b = CannonVolley.Scale(h);
            if (b <= a) grows = false;
            float c = 1f - (1f - Mathf.Min(1f, h)) * (1f - Mathf.Min(1f, h));
            if (Mathf.Abs(1f / b - (far - (far - 1f) * c)) > 1e-3f) perspective = false;
        }
        float endSlope = (CannonVolley.Scale(1f) - CannonVolley.Scale(.95f)) / .05f;
        bool late = CannonVolley.Scale(.25f) < .2f && CannonVolley.Scale(.5f) < .4f && endSlope < 1f;
        bool capped = GroundCannonTuning.DrawnSize(.44f) <= GroundCannonTuning.ShellDrawMax && GroundCannonTuning.ShellDrawMax <= .85f && GroundCannonTuning.DrawnSize(.3f) < GroundCannonTuning.DrawnSize(.44f);
        Check("its drawn size goes as 1 / distance (" + perspective + "): strictly rising (" + grows + "), small early (" + CannonVolley.Scale(.25f).ToString("0.00") + " a quarter of the way, " + CannonVolley.Scale(.5f).ToString("0.00") +
              " half-way) and no balloon at the end (it grows " + endSlope.ToString("0.00") + " a flight over its last 5%); drawn at most " + GroundCannonTuning.ShellDrawMax + " across (" + capped + ")", perspective && grows && late && capped);
        Check("its path is straight (Path(u) = u of its way, held at the landing point): where it is heading reads off its flight",
              CannonVolley.Path(0f) == 0f && Mathf.Approximately(CannonVolley.Path(.37f), .37f) && CannonVolley.Path(1f) == 1f && CannonVolley.Path(1.4f) == 1f);
        Check("the hit window opens at its dangerous moment, h " + hitFrom.ToString("0.000") + " (GroundCannonTuning.HitFrom), not at a drawn size (" + CannonVolley.Scale(hitFrom).ToString("0.00") + " there)",
              Mathf.Approximately(hitFrom, GroundCannonTuning.HitFrom) && hitFrom > .95f && hitFrom < 1f);

        // every type, both loops, at the start and the end of the pass: stepping a real salvo, a shell is lethal ONLY at full
        // size and never before; its landing marker shows only for its last MarkerSeconds
        int smallHits = 0, lethalFrames = 0, earlyLethal = 0, afterImpact = 0, markEarly = 0, carrierMarked = 0, marked = 0;
        float shortest = 99f, shortestWindow = 99f, longestWindow = 0f, shortestMark = 99f, longestMark = 0f;
        foreach (float loop in new[] { 1f, 20f })
            foreach (float intensity in new[] { 0f, 1f })
                foreach (var d in GroundCannonTuning.All)
                {
                    var v = new CannonVolley();
                    var aim = new Vector2(.3f, -3.2f);
                    v.Clear();
                    v.Add(d, aim, aim, aim + new Vector2(0f, 4f), 2.25f, -3.9f, -.7f, new System.Random(5), loop, intensity);
                    // muzzle to landing: a shell's own flight; a flak fragment's from its carrier's launch (the carrier leaves at 0)
                    for (int i = 0; i < v.shells.Length; i++)
                    {
                        var s = v.shells[i];
                        if (!s.on || s.harmless) continue;
                        shortest = Mathf.Min(shortest, s.parent < 0 ? s.flight : s.delay + s.flight);
                    }
                    var window = new float[v.shells.Length];
                    var mark = new float[v.shells.Length];
                    for (float t = 0f; t < 6f && v.Busy; t += Dt)
                    {
                        v.Step(Dt, new Vector2(50f, 50f));   // (a ship far away: nothing is ever spent on it, no shell is a dud)
                        for (int i = 0; i < v.shells.Length; i++)
                        {
                            var s = v.shells[i];
                            if (!s.on) continue;
                            if (CannonVolley.Shown(s))
                            {
                                mark[i] += Dt;
                                if (s.harmless) carrierMarked++;
                                if (s.ToImpact > GroundCannonTuning.MarkerSeconds + 1e-4f) markEarly++;
                            }
                            if (!CannonVolley.Lethal(s)) continue;
                            lethalFrames++; window[i] += Dt;
                            if (s.H < hitFrom) earlyLethal++;
                            if (s.age > s.flight + GroundCannonTuning.LingerSeconds + 1e-4f) afterImpact++;
                            // and it hits a ship on its landing point, not one clear of its disc
                            if (v.Hits(s.target, GroundCannonTuning.ShipRadius) < 0) smallHits++;
                            if (v.Hits(s.target + new Vector2(0f, s.radius + GroundCannonTuning.ShipRadius + .9f), GroundCannonTuning.ShipRadius) == i) smallHits++;
                        }
                    }
                    for (int i = 0; i < window.Length; i++) if (window[i] > 0f) { shortestWindow = Mathf.Min(shortestWindow, window[i]); longestWindow = Mathf.Max(longestWindow, window[i]); }
                    for (int i = 0; i < mark.Length; i++) if (mark[i] > 0f) { marked++; shortestMark = Mathf.Min(shortestMark, mark[i]); longestMark = Mathf.Max(longestMark, mark[i]); }
                }
        Check("only the near end of a shell can hit: " + lethalFrames + " lethal frames, none before h " + hitFrom.ToString("0.000") + ", none after the impact frame, each on its own point",
              lethalFrames > 0 && smallHits == 0 && earlyLethal == 0 && afterImpact == 0);
        // (1 - HitFrom) of the flight plus the impact frame: .07 .. .1 s, sampled at 60 fps
        Check("the hit window is short (" + shortestWindow.ToString("0.000") + ".." + longestWindow.ToString("0.000") + " s: the last " + (100f * (1f - hitFrom)).ToString("0.0") + "% of the flight + the " +
              GroundCannonTuning.LingerSeconds + " s impact frame)", shortestWindow >= GroundCannonTuning.LingerSeconds - Dt - 1e-4f && longestWindow <= (1f - hitFrom) * .9f + GroundCannonTuning.LingerSeconds + 2f * Dt);
        Check("no shell lands sooner than " + GroundCannonTuning.MinFlight + " s after it leaves a muzzle, even at loop factor 20 and the end of the pass (" + shortest.ToString("0.000") + " s)",
              shortest >= GroundCannonTuning.MinFlight - 1e-3f);
        Check("THE LANDING MARKER is small and late: up only for a shell's last " + GroundCannonTuning.MarkerSeconds + " s (and its impact frame) -- " + marked + " markers, up " + shortestMark.ToString("0.000") + ".." +
              longestMark.ToString("0.000") + " s each, " + markEarly + " frames earlier than that, " + carrierMarked + " on a flak carrier; at most " + GroundCannonTuning.MarkerAlpha + " opaque",
              marked > 0 && markEarly == 0 && carrierMarked == 0 && shortestMark >= GroundCannonTuning.MarkerSeconds - Dt - 1e-4f &&
              longestMark <= GroundCannonTuning.MarkerSeconds + GroundCannonTuning.LingerSeconds + Dt + 1e-4f && GroundCannonTuning.MarkerAlpha <= .6f);

        // a Flak's carrier never hits; its fragments leave from where it splits, with no marker at the launch
        var flak = new CannonVolley();
        flak.Begin(GroundCannonTuning.For("Ember", 2), new Vector2(0f, -3f), 2.25f, -3.9f, -.7f, new System.Random(2));   // (one barrel: one carrier)
        var carrier = flak.shells[0];
        int shown = 0, fragments = 0, badFragments = 0;
        for (int i = 0; i < flak.shells.Length; i++)
        {
            var s = flak.shells[i];
            if (!s.on) continue;
            if (CannonVolley.Shown(s)) shown++;
            if (i == 0) continue;
            fragments++;
            if (s.parent != 0 || s.harmless || !s.burst || s.from != carrier.target || s.delay < carrier.flight - 1e-4f) badFragments++;
        }
        Check("flak: a harmless carrier (" + carrier.flight.ToString("0.00") + " s, to its split point) and " + fragments + " fragments, every one an airburst, fanned out from there after it splits (" + badFragments +
              " otherwise); no marker anywhere at the launch (" + shown + ")", carrier.harmless && carrier.parent < 0 && fragments == flak.Fired - 1 && fragments >= 3 && badFragments == 0 && shown == 0);

        // THE SALVO: laid in full (more shells as the pass goes on), its shells ShotGap apart, in its shape round the led point
        int short_ = 0, offBeat = 0, badShape = 0, salvos = 0; string firstShort = "";
        foreach (float intensity in new[] { 0f, .5f, 1f })
            foreach (var d in GroundCannonTuning.All)
            {
                var v = new CannonVolley();
                Vector2 aim = new Vector2(-.6f, -2.6f), ship = new Vector2(2.25f, -1f);
                int laid0 = CannonVolley.TotalLaid;
                v.Clear();
                v.Add(d, aim, ship, aim + new Vector2(0f, 4f), 2.25f, -3.9f, -.7f, new System.Random(9), 1f, intensity);
                salvos++;
                int laid = CannonVolley.TotalLaid - laid0;
                int want = GroundCannonTuning.SalvoShells(d, intensity, 1f) + (d.pattern == CannonPattern.Flak ? d.Tubes : 0);
                if (d.pattern != CannonPattern.Curtain && laid != want) { short_++; if (firstShort == "") firstShort = d.name + " " + laid + "/" + want; }
                float gap = GroundCannonTuning.ShotGap(intensity), split = d.pattern == CannonPattern.Flak ? v.shells[0].flight : 0f;
                for (int i = 0; i < v.shells.Length; i++)
                {
                    var s = v.shells[i];
                    if (!s.on || s.harmless) continue;
                    float k = (s.delay - split) / gap;   // (a battery's volleys: tubes x gap apart, all of a volley at once)
                    // (the gravity run's Rail / Bracket keep their own beat: RailTapGap, BracketDelay -- CannonVariety in GravityRunTest)
                    if (d.pattern != CannonPattern.Rail && d.pattern != CannonPattern.Bracket && (Mathf.Abs(k - Mathf.Round(k)) > 1e-3f || k < -1e-3f)) offBeat++;
                    switch (d.pattern)
                    {
                        case CannonPattern.Heavy:
                        case CannonPattern.Tracker: if (Mathf.Abs(s.target.x - aim.x) > 1e-4f) badShape++; break;   // a column through the led point
                        case CannonPattern.Volley:
                        case CannonPattern.Curtain: if (Mathf.Abs(s.target.y - aim.y) > 1e-4f) badShape++; break;   // a row / a wall at its height
                        case CannonPattern.Ring: if (Mathf.Abs((s.target - aim).magnitude - d.spread) > 1e-3f) badShape++; break;   // a ring round it
                    }
                }
            }
        Check("every salvo is laid in full -- its type's own count as the pass turns hostile, half as many again at its end (SalvoShells) -- " + short_ + " of " + salvos + " short" + (firstShort != "" ? " (" + firstShort + ")" : ""),
              short_ == 0 && GroundCannonTuning.SalvoShells(GroundCannonTuning.For("Tide", 1), 1f, 1f) == 12 && GroundCannonTuning.SalvoShells(GroundCannonTuning.For("Tide", 1), 1f, 6f) == 15 &&
              GroundCannonTuning.SalvoShells(GroundCannonTuning.For("Tide", 2), 1f, 6f) == 7);
        Check("... its shells leave ShotGap apart (" + GroundCannonTuning.ShotGap(0f) + " s at the start of the pass, " + GroundCannonTuning.ShotGap(1f) + " s at its end; a flak's fragments from its split): " + offBeat + " off the beat",
              offBeat == 0 && Mathf.Approximately(GroundCannonTuning.ShotGap(0f), GroundCannonTuning.ShotGapStart) && Mathf.Approximately(GroundCannonTuning.ShotGap(1f), GroundCannonTuning.ShotGapEnd) &&
              GroundCannonTuning.ShotGapStart > GroundCannonTuning.ShotGapEnd);
        Check("... in its shape round the led point: a strafing column (Heavy, Tracker), a row or a wall at its height (Volley, Curtain), a ring round it (Ring) -- " + badShape + " shells out of shape", badShape == 0);
    }

    // ------------------------------------------------------------------ the turret: its glint and its lead --

    static void Aim()
    {
        const float lane = 2.25f;
        // THE GLINT: the cannon's whole tell, GlintSeconds long, then it fires
        var aim = new CannonAim { dot = new Vector2(-1f, -3.2f) };
        bool idleBefore = !aim.Glinting && !aim.Done;
        aim.Begin();
        float t = 0f; bool done = false, glintAll = true;
        while (!done && t < 2f)
        {
            done = aim.Step(Dt, new Vector2(1.5f, -3.2f), lane);
            t += Dt;
            if (!aim.Glinting) glintAll = false;
        }
        aim.End();
        Check("a cannon's whole tell is its muzzle GLINT: " + GroundCannonTuning.GlintSeconds + " s (done after " + t.ToString("0.000") + " s of frames), then its salvo fires; no long swing, no lock",
              idleBefore && done && glintAll && Mathf.Abs(t - GroundCannonTuning.GlintSeconds) <= Dt + 1e-4f && !aim.Glinting && !aim.Done &&
              GroundCannonTuning.GlintSeconds >= .15f && GroundCannonTuning.GlintSeconds <= .4f);
        // PAUSE mid-glint: the aim point and its clock hold
        var held = new CannonAim { dot = new Vector2(1f, -3f) };
        held.Begin();
        for (int i = 0; i < 6; i++) held.Step(Dt, new Vector2(-2f, -3f), lane);
        Vector2 dot = held.dot; float clockAt = held.clock;
        bool stillDone = false;
        for (int i = 0; i < 200; i++) stillDone |= held.Step(0f, new Vector2(2f, -1f), lane);
        Check("a PAUSE mid-glint holds the aim point and the glint's clock (" + clockAt.ToString("0.000") + " s), and never fires it", held.dot == dot && held.clock == clockAt && held.Glinting && !stillDone);
        // IDLE: the turret's aim point follows the ship (the guns look at you), inside the lane
        var idle = new CannonAim { dot = new Vector2(-2f, -3.2f) };
        for (int i = 0; i < 30; i++) idle.Idle(Dt, new Vector2(2f, -3.2f), lane);
        float moved = idle.dot.x + 2f;
        var edge = new CannonAim { dot = new Vector2(0f, -3.2f) };
        for (int i = 0; i < 200; i++) edge.Idle(Dt, new Vector2(9f, -3.2f), lane);
        Vector2 still = edge.dot;
        for (int i = 0; i < 50; i++) edge.Idle(0f, new Vector2(-9f, -3.2f), lane);
        Check("idle, a turret's aim point follows the ship at " + GroundCannonTuning.IdleTrackSpeed + " u/s (" + moved.ToString("0.000") + " in 30 frames), never out of the lane (" + still.x.ToString("0.00") +
              " for a ship at 9), and stands still under PAUSE", Mathf.Abs(moved - GroundCannonTuning.IdleTrackSpeed * 30f * Dt) < 1e-3f && Mathf.Abs(still.x - lane) < 1e-4f && edge.dot == still);
        // THE LEAD: slight, bounded, inside the lane
        float bound = GroundCannonTuning.LeadSeconds * GroundCannonTuning.LeadMaxSpeed, maxLead = 0f;
        int outOfLane = 0, wrong = 0;
        foreach (float x in new[] { -2.25f, -1f, 0f, 1.3f, 2.25f })
            for (float vx = -12f; vx <= 12f; vx += .5f)
            {
                var p = new Vector2(x, -3.1f);
                Vector2 l = CannonAim.Lead(p, new Vector2(vx, 3f), lane);
                maxLead = Mathf.Max(maxLead, Mathf.Abs(l.x - x));
                if (l.x < -lane - 1e-4f || l.x > lane + 1e-4f || l.y != p.y) outOfLane++;
                // a ship flying straight on (no faster than LeadMaxSpeed) flies into it
                float want = Mathf.Clamp(x + Mathf.Clamp(vx, -GroundCannonTuning.LeadMaxSpeed, GroundCannonTuning.LeadMaxSpeed) * GroundCannonTuning.LeadSeconds, -lane, lane);
                if (Mathf.Abs(l.x - want) > 1e-4f) wrong++;
            }
        Check("a salvo is aimed a SLIGHT lead ahead: where the ship will be " + GroundCannonTuning.LeadSeconds + " s on, at most " + GroundCannonTuning.LeadMaxSpeed + " u/s of its speed counted -- never more than " +
              bound.ToString("0.00") + " u off the ship (" + maxLead.ToString("0.00") + " seen), always inside the lane, at the ship's own height (" + outOfLane + " / " + wrong + " off)",
              maxLead <= bound + 1e-4f && maxLead > .5f * bound && outOfLane == 0 && wrong == 0 && bound < 1f);
        // a salvo fired at the led point is laid round it, and budgeted from where the ship really is
        var v = new CannonVolley();
        var heavy = GroundCannonTuning.For("Ember", 1);
        v.Begin(heavy, new Vector2(-1.2f, -3f), new Vector2(.9f, -3f), lane, -3.9f, -.7f, new System.Random(3));
        int onColumn = 0, n = 0; float ySum = 0f;
        for (int i = 0; i < v.shells.Length; i++)
        {
            if (!v.shells[i].on) continue;
            n++; ySum += v.shells[i].target.y;
            if (Mathf.Abs(v.shells[i].target.x + 1.2f) < 1e-4f) onColumn++;
        }
        Check("a " + heavy.name + " salvo goes where it was aimed (a column of " + onColumn + " at x -1.2, centred on y " + (n > 0 ? ySum / n : 0f).ToString("0.00") + "), not at the ship; a ship already clear of it costs it nothing in the budget (" +
              v.Fired + " fired, " + v.Dropped + " dropped)", n > 0 && onColumn == n && Mathf.Abs(ySum / n + 3f) < 1e-3f && v.Dropped == 0 && v.Fired == GroundCannonTuning.SalvoShells(heavy, 0f, 1f));
    }

    // ------------------------------------------------------------------ grounded: the grade --

    static readonly Dictionary<string, float> lumCache = new Dictionary<string, float>();
    static float Luminance(string resource)
    {
        float cached;
        if (lumCache.TryGetValue(resource, out cached)) return cached;
        return lumCache[resource] = Decode(resource);
    }

    static float Decode(string resource)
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
            float worst = 0f, least = 9f, turretWorst = 0f;
            // (GroundCannons.Paint: the base and the pad at the ground's grade; the idle turret TurretRim of the way from that
            // grade to full light -- its rim of light, so it reads -- and brighter still only for the glint / recoil frames)
            float rim = Mathf.Lerp(day, 1f, GroundCannonTuning.TurretRim);
            for (int i = 1; i <= GroundCannonTuning.PerWorld; i++)
            {
                var d = GroundCannonTuning.For(w, i);
                float lum = Luminance(d.BaseArt) * day;
                worst = Mathf.Max(worst, lum); least = Mathf.Min(least, lum);
                turretWorst = Mathf.Max(turretWorst, Luminance(d.TurretArt) * rim);
            }
            Check(w + ": as drawn, its cannon BASES (luminance " + least.ToString("0.00") + ".." + worst.ToString("0.00") + ", at the ground's grade x" + day.ToString("0.00") + ") stay under the backdrops' set-piece ceiling (" +
                  GroundCannonTuning.MaxDrawnLuminance + ") and above black; the pad (" + padLum.ToString("0.00") + ") is the ground's own material: no brighter than the ceiling's half, no dark plate",
                  worst <= GroundCannonTuning.MaxDrawnLuminance && least >= .05f && padLum >= .03f && padLum <= GroundCannonTuning.MaxDrawnLuminance * .75f);
            Check(w + ": its idle TURRETS are drawn lit above the ground's grade (x" + rim.ToString("0.00") + ": TurretRim " + GroundCannonTuning.TurretRim + " of the way to full light, the rim that makes them read) and still stay under the ceiling (" +
                  turretWorst.ToString("0.00") + " at most)", rim >= Mathf.Min(day, 1f) - 1e-4f && turretWorst > .05f && turretWorst <= GroundCannonTuning.MaxDrawnLuminance);
        }
    }

    // ------------------------------------------------------------------ readable by contrast --

    static void Contrast()
    {
        Check("the flat-fill shader the outline and the streaks are drawn with is in the build (Resources/AltitudeFill)", GroundCannons.Fill != null && GroundCannons.Fill.shader != null && GroundCannons.Fill.shader.name == "Pause/AltitudeFill");
        Check("READABLE BY CONTRAST, the knobs in sane bounds: an outline of four copies " + GroundCannonTuning.OutlineWidth + " of the cannon's width off it (ink " + GroundCannonTuning.OutlineInk + " at alpha " +
              GroundCannonTuning.OutlineAlpha + " on lit grounds, a rim of light at alpha " + GroundCannonTuning.RimAlpha + " on the dark ones), the turret's rim " + GroundCannonTuning.TurretRim + ", a beacon blinking " +
              GroundCannonTuning.BeaconOn + " s every " + GroundCannonTuning.BeaconEvery + " s at x" + GroundCannonTuning.BeaconScale + " of the cannon, the glint swelling to x" + GroundCannonTuning.GlintScale,
              GroundCannonTuning.OutlineWidth > .01f && GroundCannonTuning.OutlineWidth <= .15f && GroundCannonTuning.OutlineInk <= .1f && GroundCannonTuning.OutlineAlpha >= .7f && GroundCannonTuning.OutlineAlpha <= 1f &&
              GroundCannonTuning.RimAlpha >= .5f && GroundCannonTuning.RimAlpha <= 1f && GroundCannonTuning.TurretRim > .2f && GroundCannonTuning.TurretRim <= .85f &&
              GroundCannonTuning.BeaconEvery >= .6f && GroundCannonTuning.BeaconEvery <= 2f && GroundCannonTuning.BeaconOn >= .1f && GroundCannonTuning.BeaconOn <= GroundCannonTuning.BeaconEvery * .4f &&
              GroundCannonTuning.BeaconScale >= .25f && GroundCannonTuning.BeaconScale <= .7f && GroundCannonTuning.GlintScale > GroundCannonTuning.BeaconScale && GroundCannonTuning.GlintScale <= 1.2f);
        // the outline's colour against the base AS DRAWN (its art's luminance x the ground's grade): ink well under it on the lit
        // grounds, a rim of light well over it on the dark ones (Ember's crust, Storm's night decks)
        foreach (string w in Planets)
        {
            float dim = GroundCannonTuning.DimFor(null), least = 9f, most = 0f, line = 0f;
            bool rim = GroundCannonTuning.RimLit(w);
            for (int i = 1; i <= GroundCannonTuning.PerWorld; i++)
            {
                var d = GroundCannonTuning.For(w, i);
                float drawn = Luminance(d.BaseArt) * dim;
                least = Mathf.Min(least, drawn); most = Mathf.Max(most, drawn);
                line = rim ? Mathf.Min(i == 1 ? 9f : line, Lum(GroundCannonTuning.OutlineColor(d))) : Mathf.Max(line, Lum(GroundCannonTuning.OutlineColor(d)));
            }
            Check(w + ": its outline " + (rim ? "is a RIM OF LIGHT in the world's colour (luminance " + line.ToString("0.00") + ") well over" : "is INK (luminance " + line.ToString("0.00") + ") well under") +
                  " its bases as drawn (" + least.ToString("0.00") + ".." + most.ToString("0.00") + ")", (rim == (w == "Ember" || w == "Storm")) && (rim ? line >= most + .2f : line <= least - .05f));
        }
        Check("... and the sizes are not what changed: the base is still SizeFor (BasePixels x the tile's " + GroundCannonTuning.PixelUnits.ToString("0.0000") + " u a pixel) on every world",
              Mathf.Approximately(GroundCannonTuning.SizeFor("Frost"), 27f * GroundCannonTuning.TileGroundUnits / 896f) && Mathf.Approximately(GroundCannonTuning.SizeFor("Ember"), 44f * GroundCannonTuning.TileGroundUnits / 896f));
        int o = GroundCannonTuning.Order;
        Check("the emplacement's draw order (" + o + ": pad +0, contact shadow +1, outline copies +2, base +3, turret outline +4, turret +5, flash +6, beacon +7 = " + (o + 7) + ") sits over every backdrop layer (from " +
              BackdropCatalog.BaseOrder + ", 10 a layer) and under the far shells (" + GroundCannonTuning.ShellFarOrder + "), the ship's shadow (" + AltitudeShipFx.ShadowOrder + ") and the veil (" + AltitudeVeil.Order + ")",
              o == AltitudeVeil.Order - 10 && o + 7 < GroundCannonTuning.ShellFarOrder && o + 7 < AltitudeShipFx.ShadowOrder && o + 7 < AltitudeVeil.Order - 2 && o > BackdropCatalog.BaseOrder + 10 * 20);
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
            string menu = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/UI/DeveloperMenuPanel.cs"));
            Check("its row is built beside BOSS RUSH's in the DEVELOPER MENU (RUN section; the menu opens only in developer mode)",
                  menu.Contains("Row(ref y, DescentName, ToggleDescentRush)") && menu.Contains("BossRushName") && menu.Contains("DescentDev.NextRushMode"));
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
                    for (float t = 0f; t < 96f; t += Dt)   // (a low boss world's pass runs 84 s from the jump to its boss)
                    {
                        float left = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - level);
                        float lead = AltitudeTuning.LowBoss(w) && pass.Phase != AltitudePhase.Cruise && pass.Phase != AltitudePhase.Done ? AltitudeTuning.LowBossWarnSeconds : AltitudeTuning.BossWarnSeconds;
                        near = left <= lead; running = level >= WorldManager.BaselineWorldSeconds;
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
                DescentDev.SkipOverride = c => { clock = c; secondsLeft = WorldManager.BaselineWorldSeconds - c; };
                Level(5f);
                int divesSeen = 0; var lastPhase = AltitudePhase.Cruise;
                StepLive(wb, 150f, () =>
                {
                    if (AltitudeChange.Phase == AltitudePhase.Dive && lastPhase != AltitudePhase.Dive) divesSeen++;
                    lastPhase = AltitudeChange.Phase;
                });
                Check("LOOP: the descent segment replays (" + divesSeen + " dives in 150 s, " + DescentDev.Replays + " replays, " + DescentDev.Skips + " jumps), never reaching the boss warning",
                      DescentDev.LoopEnabled && divesSeen >= 2 && DescentDev.Replays >= 1 && DescentDev.Skips == DescentDev.Replays + 1 && clock < WorldManager.BaselineWorldSeconds - 30f);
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

    // ------------------------------------------------------------------ fairness: one salvo --

    static void Fairness()
    {
        foreach (var screen in Screens)
        {
            var sim = new PatternSim();
            sim.FitLane(screen.w, screen.h);
            float half = sim.shipHalf, bottom = sim.zoneBottom, top = sim.zoneTop;
            foreach (float loop in new[] { 1f, 20f })
            {
                int hits = 0, salvos = 0, empty = 0, laid = 0, fired = 0, dropped = 0, duds = 0; float worst = 99f; string firstHit = "";
                foreach (float intensity in new[] { 0f, 1f })
                    foreach (var d in GroundCannonTuning.All)
                    {
                        int seeds = TestHarness.FullLane ? 8 : 4;
                        for (int seed = 0; seed < seeds; seed++)
                            foreach (float share in new[] { -1f, -.6f, 0f, .6f, 1f })
                            {
                                var v = new CannonVolley();
                                Vector2 ship = new Vector2(share * half, Mathf.Lerp(bottom, top, (seed % 5) / 4f));
                                // (aimed dead on the ship; every third salvo a little off it, as after a sidestep the lead did not see)
                                Vector2 aimAt = seed % 3 == 2 ? new Vector2(Mathf.Clamp(ship.x + (seed % 2 == 0 ? .7f : -.7f), -half, half), ship.y) : ship;
                                int laid0 = CannonVolley.TotalLaid;
                                v.Clear();
                                int f = v.Add(d, aimAt, ship, aimAt + new Vector2(0f, 4f), half, bottom, top, new System.Random(seed * 31 + 7), loop, intensity);
                                salvos++; fired += f; dropped += v.Dropped; laid += CannonVolley.TotalLaid - laid0;
                                bool hit = false;
                                for (float t = 0f; v.Busy && t < 8f; t += Dt)
                                {
                                    // the pilot: walks to the safe lane, and nothing else
                                    ship.x = Mathf.MoveTowards(ship.x, v.SafeX(ship, PilotPad), PilotSpeed * Dt);
                                    v.Step(Dt, ship);
                                    if (v.Hits(ship, PatternSim.ShipRadius) >= 0) hit = true;
                                    for (int i = 0; i < v.shells.Length; i++)
                                        if (CannonVolley.Lethal(v.shells[i])) worst = Mathf.Min(worst, (v.shells[i].target - ship).magnitude - v.shells[i].radius - PatternSim.ShipRadius);
                                }
                                duds += v.Duds;
                                if (f - v.Duds <= (d.pattern == CannonPattern.Flak ? 1 : 0)) empty++;
                                if (hit) { hits++; if (firstHit == "") firstHit = d.world + " " + d.name + " from " + share + " seed " + seed + " intensity " + intensity; }
                            }
                    }
                string tag = screen.w + "x" + screen.h + " (lane +-" + half.ToString("0.00") + "), loop factor " + loop;
                Check(tag + ": a pilot who walks to the safe lane at the budget's " + PilotSpeed + " u/s is never hit by one salvo (" + salvos + " salvos of all 18 types from every start, as the pass turns hostile and at its end, " +
                      hits + " hits" + (firstHit != "" ? ", first: " + firstHit : "") + "; closest " + worst.ToString("0.00") + " clear)", hits == 0 && worst > .02f && salvos > 0);
                Check(tag + ": the budget leaves every salvo its shells (" + empty + " empty; " + dropped + " dropped + " + duds + " duds of " + laid + " laid = " + (100f * (dropped + duds) / Mathf.Max(1, laid)).ToString("0.0") + "%)",
                      empty == 0 && dropped + duds <= laid * .08f);
            }
        }
        Check("the budget's walker is slower than the ship (" + GroundCannonTuning.BudgetSpeed + " < " + DodgeBot.Speed + " u/s), keeps a wider berth (+" + GroundCannonTuning.BudgetMargin +
              "), and knows a landing point only " + GroundCannonTuning.BudgetSight.ToString("0.00") + " s before it lands (" + GroundCannonTuning.SightSeconds + " s, less " + GroundCannonTuning.BudgetReaction + " s to react)",
              GroundCannonTuning.BudgetSpeed < DodgeBot.Speed && Mathf.Approximately(GroundCannonTuning.ShipRadius, PatternSim.ShipRadius) && GroundCannonTuning.BudgetMargin > .06f &&
              Mathf.Approximately(GroundCannonTuning.BudgetSight, GroundCannonTuning.SightSeconds - GroundCannonTuning.BudgetReaction) && GroundCannonTuning.BudgetReaction >= .1f &&
              GroundCannonTuning.BudgetSight >= GroundCannonTuning.MarkerSeconds);
        float shortestLoop20 = 99f;
        foreach (var d in GroundCannonTuning.All) shortestLoop20 = Mathf.Min(shortestLoop20, Mathf.Max(GroundCannonTuning.MinFlight, d.flight * GroundCannonTuning.FlightScale(20f)));
        Check("later loops shorten the flights, never under x" + GroundCannonTuning.MinFlightScale + " (x" + GroundCannonTuning.FlightScale(20f).ToString("0.00") + " at factor 20) nor under " +
              GroundCannonTuning.MinFlight + " s (" + shortestLoop20.ToString("0.000") + " s the quickest)", GroundCannonTuning.FlightScale(1f) == 1f && GroundCannonTuning.FlightScale(20f) >= GroundCannonTuning.MinFlightScale &&
              GroundCannonTuning.FlightScale(20f) < 1f && shortestLoop20 >= GroundCannonTuning.MinFlight);
        Check("the barrage's clock: shells " + GroundCannonTuning.ShotGap(0f) + " s apart as the pass turns hostile, " + GroundCannonTuning.ShotGap(.5f).ToString("0.000") + " half-way, " + GroundCannonTuning.ShotGap(1f) +
              " at its end, over the pass's " + GroundCannonTuning.RampSeconds + " s; spells of " + GroundCannonTuning.SalvoSeconds(0f) + ".." + GroundCannonTuning.SalvoSeconds(1f) + " s with a " + GroundCannonTuning.LullSeconds +
              " s lull (" + GroundCannonTuning.EliteTurnSeconds + " s with an elite in the fight)",
              GroundCannonTuning.ShotGap(.5f) < GroundCannonTuning.ShotGap(0f) && GroundCannonTuning.ShotGap(.5f) > GroundCannonTuning.ShotGap(1f) && GroundCannonTuning.ShotGap(2f) == GroundCannonTuning.ShotGap(1f) &&
              Mathf.Approximately(GroundCannonTuning.RampSeconds, AltitudeTuning.ThreatSeconds) && GroundCannonTuning.SalvoSeconds(1f) > GroundCannonTuning.SalvoSeconds(0f) &&
              GroundCannonTuning.LullSeconds > 0f && GroundCannonTuning.EliteTurnSeconds > GroundCannonTuning.LullSeconds);
    }

    // ------------------------------------------------------------------ fairness: THE BARRAGE --

    // One minute of THE BARRAGE scheduled as GroundCannons.Fire schedules it -- one cannon glints at a time for GlintSeconds;
    // then its whole salvo is laid into the one pool (CannonVolley.Add, aimed at CannonAim.Lead from the ship's smoothed
    // velocity) and the next glint is timed so its first shell leaves ShotGap after this salvo's last; spells of SalvoSeconds
    // with a LullSeconds breath between; Intensity over RampSeconds -- with no elite in the fight, the world's three types
    // taking turns from three muzzles above the lane, flown by a pilot who walks to SafeX at `speed`.
    public struct BarrageRun
    {
        public int laid, dropped, duds, fired, hits, salvos, spells, peak, early20, late20, gapsEarly, gapsLate;
        public float closest, gapEarly, gapLate;
        public string firstHit;
    }

    static readonly float[] launchBuf = new float[GroundCannonTuning.MaxShells];

    public static BarrageRun BarrageMinute(string world, float laneHalf, float bottom, float top, float loop, float speed, int seed)
    {
        const float dt = 1f / 60f;
        var run = new BarrageRun { closest = 99f, firstHit = "" };
        var v = new CannonVolley();
        var rng = new System.Random(seed);
        Vector2 ship = new Vector2(((seed % 3) - 1) * laneHalf * .5f, Mathf.Lerp(bottom, top, .3f)), was = ship, vel = Vector2.zero;
        var muzzles = new[] { new Vector2(-1.6f, 2.6f), new Vector2(0f, 3.4f), new Vector2(1.6f, 2.2f) };
        var aim = new CannonAim();
        bool glinting = false, inSpell = false;
        float volleyIn = GroundCannonTuning.FirstVolleySeconds, spellLeft = 0f, hostileFor = 0f, lastLaunch = -1f;
        int turn = 0, lastSpell = -1, laid0 = CannonVolley.TotalLaid;
        double sumEarly = 0, sumLate = 0;
        for (float t = 0f; t < GroundCannonTuning.RampSeconds + 2f; t += dt)
        {
            bool hostile = t < GroundCannonTuning.RampSeconds;
            if (v.Salvos > 0) ship.x = Mathf.MoveTowards(ship.x, v.SafeX(ship, PilotPad), speed * dt);
            vel = Vector2.Lerp(vel, (ship - was) / dt, .35f);
            was = ship;
            if (hostile) hostileFor += dt;
            float intensity = Mathf.Clamp01(hostileFor / GroundCannonTuning.RampSeconds);
            if (glinting)
            {
                if (!hostile) { glinting = false; aim.End(); }
                else if (aim.Step(dt, ship, laneHalf))
                {
                    glinting = false; aim.End();
                    var def = GroundCannonTuning.For(world, GroundCannonTuning.TypeAt(turn));
                    int live = v.Live, before = CannonVolley.TotalLaid;
                    int fired = v.Add(def, CannonAim.Lead(ship, vel, laneHalf), ship, muzzles[turn % muzzles.Length], laneHalf, bottom, top, rng, loop, intensity);
                    turn++;
                    run.salvos++;
                    run.peak = Mathf.Max(run.peak, live + CannonVolley.TotalLaid - before);
                    run.fired += fired; run.dropped += v.Dropped;
                    if (t < 20f) run.early20 += fired; else if (t >= GroundCannonTuning.RampSeconds - 20f) run.late20 += fired;
                    // this salvo's launches, in order (salvos never interleave: the next one starts after the last of these)
                    int n = 0;
                    for (int i = 0; i < v.shells.Length; i++) if (v.shells[i].on && v.shells[i].salvo == v.Salvos) launchBuf[n++] = -v.shells[i].age;
                    System.Array.Sort(launchBuf, 0, n);
                    for (int k = 0; k < n; k++)
                    {
                        float at = t + launchBuf[k];
                        if (lastSpell == run.spells && lastLaunch >= 0f)
                        {
                            if (at < 10f) { sumEarly += at - lastLaunch; run.gapsEarly++; }
                            else if (at >= GroundCannonTuning.RampSeconds - 10f) { sumLate += at - lastLaunch; run.gapsLate++; }
                        }
                        lastLaunch = at; lastSpell = run.spells;
                    }
                    float last = n > 0 ? launchBuf[n - 1] : 0f;
                    volleyIn = Mathf.Max(0f, last + GroundCannonTuning.VolleyGap(def, intensity) - GroundCannonTuning.GlintSeconds);
                }
            }
            else volleyIn -= dt;
            if (inSpell)
            {
                spellLeft -= dt;
                if (spellLeft <= 0f || !hostile) { inSpell = false; volleyIn = Mathf.Max(volleyIn, GroundCannonTuning.LullSeconds); }
            }
            // (a new spell on a clear board only)
            if (hostile && !glinting && volleyIn <= 0f && (inSpell || !v.Threat))
            {
                if (!inSpell) { inSpell = true; spellLeft = GroundCannonTuning.SalvoSeconds(intensity); run.spells++; }
                glinting = true; aim.Begin();
            }
            v.Step(dt, ship);
            for (int i = 0; i < v.shells.Length; i++)
                if (CannonVolley.Lethal(v.shells[i]))
                    run.closest = Mathf.Min(run.closest, (v.shells[i].target - ship).magnitude - v.shells[i].radius - GroundCannonTuning.ShipRadius);
            int h = v.Hits(ship, GroundCannonTuning.ShipRadius);
            while (h >= 0)
            {
                run.hits++;
                if (run.firstHit == "") { var hd = GroundCannonTuning.For(world, v.shells[h].kind); run.firstHit = (hd != null ? hd.name : "?") + " at " + t.ToString("0.00") + " s"; }
                v.Spend(h);   // (as a hit does in the game)
                h = v.Hits(ship, GroundCannonTuning.ShipRadius);
            }
        }
        run.laid = CannonVolley.TotalLaid - laid0;
        run.duds = v.Duds;
        run.gapEarly = run.gapsEarly > 0 ? (float)(sumEarly / run.gapsEarly) : 0f;
        run.gapLate = run.gapsLate > 0 ? (float)(sumLate / run.gapsLate) : 0f;
        return run;
    }

    static void Barrage()
    {
        int screenIndex = 0;
        foreach (var screen in Screens)
        {
            var sim = new PatternSim();
            sim.FitLane(screen.w, screen.h);
            float half = sim.shipHalf, bottom = sim.zoneBottom, top = sim.zoneTop;
            foreach (float loop in new[] { 1f, 20f })
            {
                int runs = 0, hits = 0, laid = 0, dropped = 0, duds = 0, fired = 0, peak = 0, ramped = 0, minFired = int.MaxValue, maxFired = 0, gapsE = 0, gapsL = 0;
                double sumE = 0, sumL = 0; float closest = 99f; string firstHit = "";
                for (int w = 0; w < Planets.Length; w++)
                {
                    bool rampsUp = true;
                    foreach (float speed in new[] { PilotSpeed, FastPilot })
                    {
                        var r = BarrageMinute(Planets[w], half, bottom, top, loop, speed, 11 + w * 7 + screenIndex * 101 + (int)loop);
                        runs++; hits += r.hits; laid += r.laid; dropped += r.dropped; duds += r.duds; fired += r.fired; peak = Mathf.Max(peak, r.peak);
                        minFired = Mathf.Min(minFired, r.fired); maxFired = Mathf.Max(maxFired, r.fired);
                        closest = Mathf.Min(closest, r.closest);
                        if (r.hits > 0 && firstHit == "") firstHit = Planets[w] + " at " + speed + " u/s: " + r.firstHit;
                        if (r.late20 <= r.early20) rampsUp = false;
                        sumE += r.gapEarly * r.gapsEarly; gapsE += r.gapsEarly; sumL += r.gapLate * r.gapsLate; gapsL += r.gapsLate;
                    }
                    if (rampsUp) ramped++;
                }
                float rate = (dropped + duds) / (float)Mathf.Max(1, laid);
                float gapE = gapsE > 0 ? (float)(sumE / gapsE) : 0f, gapL = gapsL > 0 ? (float)(sumL / gapsL) : 0f;
                string tag = screen.w + "x" + screen.h + " (lane +-" + half.ToString("0.00") + "), loop factor " + loop + ": THE BARRAGE";
                Check(tag + " is fair -- a minute of it on every planet, overlapping salvos and all, and a pilot walking to the safe lane at " + PilotSpeed + " and " + FastPilot + " u/s is never hit (" + runs + " runs, " +
                      fired + " shells, " + hits + " hits" + (firstHit != "" ? ", first: " + firstHit : "") + "; closest " + closest.ToString("0.00") + " clear)", hits == 0 && runs == 2 * Planets.Length && fired > 0);
                Check(tag + ": the fairness budget takes out little -- " + dropped + " dropped + " + duds + " duds of " + laid + " laid = " + (100f * rate).ToString("0.0") + "% (under 25%); " + minFired + ".." + maxFired +
                      " shells a minute per world", rate < .25f && minFired >= 270 && maxFired <= 1200);   // (volleys like the art: about 280..430 a minute; 1.3.0: the
                                                                                                           // gravity run's long-tell guns -- Rail, Bracket -- fire fewer, telegraphed shells: the floor was 350)
                Check(tag + ": the pool is never full -- at most " + peak + " of its " + GroundCannonTuning.MaxShells + " slots in use as a salvo is laid (no salvo cut short)", peak > 0 && peak < GroundCannonTuning.MaxShells);
                Check(tag + ": the cadence ramps -- inside a spell, shells leave " + gapE.ToString("0.000") + " s apart on average over the first 10 s (about " + GroundCannonTuning.ShotGapStart + "), " + gapL.ToString("0.000") +
                      " s over the last 10 s (about " + GroundCannonTuning.ShotGapEnd + "; a flak's split pause counts in both), and " + ramped + " of " + Planets.Length + " worlds fire more in the last 20 s than in the first 20",
                      gapE >= .085f && gapE <= .145f && gapL >= .045f && gapL <= .085f && gapL < gapE * .75f && ramped == Planets.Length);
            }
            screenIndex++;
        }
    }

    // ------------------------------------------------------------------ perf: firing allocates nothing --

    static long FirePool(CannonVolley v, int seed)
    {
        var rng = new System.Random(seed);
        Vector2 ship = new Vector2(0f, -3.2f);
        long before = System.GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 600; i++)
        {
            if (i % 12 == 0)
            {
                var d = GroundCannonTuning.All[(i / 12) % GroundCannonTuning.All.Length];
                v.Add(d, CannonAim.Lead(ship, new Vector2(2f, 0f), 2.25f), ship, new Vector2(0f, 3f), 2.25f, -3.9f, -.7f, rng, 1f, i / 600f);
            }
            ship.x = Mathf.MoveTowards(ship.x, v.SafeX(ship, PilotPad), PilotSpeed * Dt);
            v.Step(Dt, ship);
            v.Hits(ship, GroundCannonTuning.ShipRadius);
        }
        return System.GC.GetAllocatedBytesForCurrentThread() - before;
    }

    static void FiringAllocatesNothing()
    {
        // the same 600 frames twice: the first warms every path (the budget's scratch pool, the last word, the JIT), the second is measured
        var warm = new CannonVolley(); var measured = new CannonVolley();
        FirePool(warm, 31);
        long used = FirePool(measured, 31);
        Check("firing allocates nothing: 50 salvos laid (CannonVolley.Add and its budget) and 600 frames of the pool (Step and its last word, SafeX, Hits) -- " + used + " B (" + measured.Salvos + " salvos, " +
              measured.Duds + " duds)", used == 0 && measured.Salvos == 50);
    }

    // ------------------------------------------------------------------ PAUSE --

    static void PauseHoldsShells()
    {
        foreach (var d in new[] { GroundCannonTuning.For("Ember", 1), GroundCannonTuning.For("Desert", 2), GroundCannonTuning.For("Verdant", 1), GroundCannonTuning.For("Frost", 3) })
        {
            var v = new CannonVolley();
            Vector2 ship = new Vector2(.4f, -3f);
            v.Begin(d, ship, 2.25f, -3.9f, -.7f, new System.Random(11));
            int fired = v.Fired;
            for (float t = 0f; t < d.flight * .6f; t += Dt) v.Step(Dt, ship);
            var before = (CannonShell[])v.shells.Clone();
            float clockBefore = v.Clock; int dudsBefore = v.Duds;
            // PAUSE: the world's dt is 0, the pilot blinks somewhere else
            for (int i = 0; i < 300; i++) v.Step(0f, new Vector2(-2f, -1f));
            bool held = v.Clock == clockBefore && v.Duds == dudsBefore;
            for (int i = 0; i < before.Length; i++)
            {
                var a = before[i]; var b = v.shells[i];
                if (a.on != b.on || a.age != b.age || a.target != b.target || a.from != b.from || a.flight != b.flight || a.radius != b.radius || a.spent != b.spent || a.dud != b.dud || a.delay != b.delay) held = false;
            }
            Check(d.name + ": a PAUSE freeze holds every shell exactly (its age, where it is going, where it left from, its flight, a dud or not), wherever the pilot blinks", held);
            // a pause-blink to the spot of the lane farthest from every landing point still to come is a dodge
            Vector2 away = ship; float room = -99f;
            for (float x = -2.25f; x <= 2.25f + 1e-3f; x += .25f)
                for (float y = -3.9f; y <= -.7f + 1e-3f; y += .4f)
                {
                    float clear = 99f;
                    foreach (var s in v.shells) if (CannonVolley.Armed(s)) clear = Mathf.Min(clear, (s.target - new Vector2(x, y)).magnitude - s.radius);
                    if (clear > room) { room = clear; away = new Vector2(x, y); }
                }
            int hit = 0, added = 0, everOn = 0;
            foreach (var s in before) if (s.on) everOn++;
            for (float t = 0f; t < 6f && v.Busy; t += Dt)
            {
                v.Step(Dt, away);
                if (v.Hits(away, PatternSim.ShipRadius) >= 0) hit++;
                for (int i = 0; i < before.Length; i++) if (!before[i].on && v.shells[i].on) added++;
            }
            Check(d.name + ": resumed, the same " + everOn + " shells carry on to where they were going -- none re-fired, none added (" + added + "; " + fired + " fired) -- and a blink " + room.ToString("0.00") +
                  " clear of every landing point is a dodge (" + hit + " hits)", everOn > 0 && room > PatternSim.ShipRadius + .05f && added == 0 && hit == 0 && v.Fired == fired && !v.Busy && v.Clock > clockBefore);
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

    static void Level(float at) { clock = at; secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - at); live = true; forceClimb = false; bossNear = bossRunning = false; }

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
            int offGuns = 0, wet = 0;
            bool gunsOnly = set.Director.GunGroundOnly;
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
                    // a story that names its gun ground: on its discs and nowhere else, never on water
                    if (gunsOnly && !set.Director.OnGunGround(x, gy, rx * .98f, ry * .98f)) offGuns++;
                    if (gunsOnly && world != "Desert" && planner.Match(x, gy, rx, ry, GroundClass.Water) > 0f) wet++;   // (the Desert's W is its soft sand)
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
                        // (only the turret turns: the base, its outline, the pad and the shadow never do)
                        if (root.localRotation != Quaternion.identity || pad.localRotation != Quaternion.identity || shadow.localRotation != Quaternion.identity) turned++;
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
            Check(tag + ": cannons came in over the pass (" + GroundCannons.Placed + " placed, up to " + peakAlive + " alive; " + GroundCannons.Volleys + " salvos from " + GroundCannons.Charges + " glints in " +
                  GroundCannons.Spells + " spells, " + GroundCannons.ShellsFired + " shells)",
                  GroundCannons.Placed >= 2 && peakAlive <= GroundCannonTuning.Pool && seen > 0 && GroundCannons.Volleys >= 1 && GroundCannons.Charges >= GroundCannons.Volleys);
            Check(tag + ": every cannon stands on its story ground (" + onStory + " looks), else on its fallback ground (" + onFallback + "), never anywhere else (" + badClass + ")" + (world == "Tide" ? "; on water only on the moored floating platform (" + loose + " loose)" : ""), badClass == 0 && loose == 0 && onStory + onFallback == seen);
            Check(tag + ": grounded -- pad under contact shadow under base under turret, the shadow down-right, all drawn at the ground's grade (" + ungrounded + " / " + tooBright + "), only the turret turns: the base, pad and shadow never (" + turned + ")",
                  ungrounded == 0 && tooBright == 0 && turned == 0);
            Check(tag + ": clear of the painted keep-outs, or (" + insideKeepOut + " looks) standing as the painted place itself with its whole footprint on its ground (" + onKeepOut + " otherwise); never on a prop (" + onProp +
                  "), never on another cannon (" + overlap + ")", onKeepOut == 0 && onProp == 0 && overlap == 0);
            if (gunsOnly)
                Check(tag + ": its story names its gun ground (" + set.Director.Guns.Count + " discs): every cannon stands on a disc (" + offGuns + " off) and none on water (" + wet + ")", offGuns == 0 && wet == 0);
            Check(tag + ": spread out, never clumped: the two closest are " + closest.ToString("0.00") + " ground units apart (>= " + GroundCannonTuning.MinSpacing + ")", closest >= GroundCannonTuning.MinSpacing - 1e-3f);
            Check(tag + ": each one's footprint is claimed on the planner, so props, sites, worms, wanderers and whales keep clear (" + unclaimed + " unclaimed looks)", unclaimed == 0);
            Check(tag + ": drawn at root + k x its ground place and k x its size at every zoom (" + zooms + " zoom steps; " + offPlace + " / " + offSize + " off), on the ground plane (" + notGround + ")",
                  zooms > 20 && offPlace == 0 && offSize == 0 && notGround == 0);
            Check(tag + ": after the pass they are gone with the ground (" + GroundCannons.ActiveCannons + " left, phase " + AltitudeChange.Phase + ")", AltitudeChange.Phase == AltitudePhase.Done);
        }
        GroundCannons.AllowOverride = null;
    }

    // ------------------------------------------------------------------ the story's gun ground, every world --

    // Every installed variant of `world` whose story names its gun ground (BackdropDirector.Guns): every disc has room for a cannon on firm
    // ground; on a gun-ground-only world (all but Ember, whose open flats are story ground too) the seeding is REPLAYED over the whole loop
    // with the placement's own search (GroundCannons.GunSpot): at the dive's SeedAt, one cannon in the view's band [.12, .42] x top, one in
    // [.5, .82] x top, one just above the view, MinSpacing apart -- on a 1080 x 1920 phone (the smaller view), 2+ at every travel offset.
    static void GunGroundAll(string world)
    {
        var spec = BackdropCatalog.For(world);
        int sets = Mathf.Max(1, spec.variantSets), withGuns = 0;
        for (int vnt = 1; vnt <= sets; vnt++)
        {
            if (spec.variantSets > 0 && !BackdropVariants.For(world).Installed(vnt)) continue;
            // (only a variant with gun data is built: guns.json, or Ember's overlays.json)
            string folder = BackdropCatalog.TileFolder(world, vnt);
            if (world != "Ember" && Resources.Load<TextAsset>(folder + GunGround.File) == null) continue;
            var wb = Fresh(world, vnt, 1080, 1920);
            var set = wb.Current;
            var dir = set != null ? set.Director : null;
            var planner = dir != null ? dir.GroundPlan : null;
            string tag = world + " v" + vnt;
            if (dir == null || planner == null || !planner.Ready || !dir.HasGunGround) { if (world != "Ember") Check(tag + ": its guns.json is loaded as its gun ground", false); continue; }
            withGuns++;
            var guns = dir.Guns;
            var def = GroundCannonTuning.For(world, 1);
            float size = GroundCannonTuning.SizeFor(world);
            var foot = GroundCannonTuning.Rule(def);
            float rx = GroundPlanner.HalfX(foot, size), ry = GroundPlanner.HalfY(foot, size);
            GroundClass land = def.alt & GroundClass.Land;
            // EVERY DISC HAS ROOM: some spot in it where the whole footprint is on the disc, wholly on the story ground (else the land
            // fallback), never on water (but the Desert's sand), and clear of the live props
            int roomless = 0; string firstRoomless = "";
            float k = guns.TileW / planner.Tile.TileWidth;      // texels per unit
            for (int i = 0; i < guns.Count; i++)
            {
                float cx; double cgy;
                guns.Centre(planner, set.HalfHeight, i, out cx, out cgy);
                float r = guns.Discs[i].r / k;
                bool room = false;
                // (a grid centred on the disc, half the search's step: a roof-sized disc has only a few spots)
                float step = GroundCannons.GunScanStep * .5f;
                int n = Mathf.CeilToInt(r / step);
                for (int jy = -n; jy <= n && !room; jy++)
                    for (int ix = -n; ix <= n && !room; ix++)
                    {
                        float x = cx + ix * step; double gy = cgy + jy * step;
                        if (!dir.OnGunGround(x, gy, rx, ry)) continue;
                        bool ground = planner.Match(x, gy, rx, ry, def.on) >= .999f || (land != GroundClass.None && planner.Match(x, gy, rx, ry, land) >= .999f);
                        bool dry = world == "Desert" || planner.Match(x, gy, rx, ry, GroundClass.Water) == 0f;
                        room = ground && dry && !(dir.GunGroundOnly ? dir.GunTaken(x, gy, rx, ry) : dir.GroundPropsTaken(x, gy, rx, ry));
                    }
                if (!room) { roomless++; if (firstRoomless == "") firstRoomless = " -- first: #" + guns.Discs[i].i + " " + guns.Discs[i].kind + " (" + guns.Discs[i].x + ", " + guns.Discs[i].y + ")"; }
            }
            Check(tag + ": every one of its " + guns.Count + " gun discs has room for a cannon on firm ground, clear of the live props (" + roomless + " without" + firstRoomless + ")", roomless == 0 && guns.Count > 0);
            if (!dir.GunGroundOnly) continue;
            // THE REPLAY: the whole pass, from every travel offset of the loop
            var rep = ReplayGunPass(world, set, dir, planner, size, rx, ry);
            Check(tag + ": the low pass replayed over the whole loop (" + GunReplayOffsets + " travel offsets, 1080 x 1920: the seeds at the dive's SeedAt, then one above the view as the newest rides in, the ground at the low pass's " +
                  rep.speed.ToString("0.000") + " u/s to the wind-down): 2+ cannons placed on its gun ground on every pass and 1+ seen in view while it is hostile (" + rep.placed + " placed / " + rep.seen +
                  " seen at the fewest, at " + rep.at.ToString("0.00") + " of the loop; " + rep.seedsInView + " seeds in view), every one on a disc (" + rep.off + " off), none on water (" + rep.wet + ")",
                  rep.placed >= 2 && rep.seen >= 1 && rep.off == 0 && rep.wet == 0);
        }
        if (world == "Ember") Check("Ember: its story loops name their gun ground (" + withGuns + " variants)", withGuns >= 2);
    }

    // ON THE RING (playtest 2026-12-01: a Hollin Bank stack's cannon sat low-right, partly off its painted gun pit). Over a low
    // pass, every cannon placed on a gun-ground world is DRAWN centred on its disc -- its drawn place read off the drawn tile copy
    // under it (the sprite's own bounds: an independent check of GroundPlanner.UV / GunGround.CentreIn, the ground scale and the
    // tile's columns), within RingTexels of the nearest disc's centre.
    const float RingTexels = 2f;
    static void RingCentred(string world, int variant)
    {
        string tag = world + " v" + variant;
        if (!BackdropVariants.For(world).Installed(variant)) { Check(tag + ": installed (ring centring)", false); return; }
        var wb = Fresh(world, variant);
        var set = wb.Current;
        var planner = set.Director.GroundPlan;
        var guns = set.Director.Guns;
        if (planner == null || guns == null || !set.Director.GunGroundOnly) { Check(tag + ": a gun-ground-only story loop (ring centring)", false); return; }
        GroundCannons.ResetCounters();
        GroundCannons.AllowOverride = () => true;
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        var seen = new HashSet<string>();
        int measured = 0, unread = 0; float worst = 0f; string worstAt = "";
        System.Action each = () =>
        {
            for (int i = 0; i < GroundCannonTuning.Pool; i++)
            {
                float x, rx, ry; double gy; Transform root; CannonDef d;
                if (!GroundCannons.CannonAt(i, out x, out gy, out rx, out ry, out root, out d)) continue;
                if (!seen.Add(i + "@" + gy.ToString("0.0000"))) continue;
                float off; int disc;
                if (!DrawnOffDisc(planner.Tile, guns, root.position, out off, out disc)) { unread++; continue; }
                measured++;
                if (off > worst) { worst = off; worstAt = " (" + d.name + " on #" + guns.Discs[disc].i + " " + guns.Discs[disc].kind + " at " + guns.Discs[disc].x + ", " + guns.Discs[disc].y + ")"; }
            }
        };
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + (TestHarness.FullLane ? AltitudeTuning.ThreatSeconds : 20f), each);
        GroundCannons.AllowOverride = null;
        Check(tag + ": every cannon drawn centred on its gun disc's painted ring -- " + measured + " measured off the drawn tile, the worst " + worst.ToString("0.00") + " texels off its centre" + worstAt +
              " (at most " + RingTexels + "; " + unread + " not over a drawn tile copy)", measured >= 2 && unread == 0 && worst <= RingTexels);
    }

    // Where `p` (world) is drawn on the ground tile, in tile texels (row 0 = the image's top), read off the drawn copy under it, and
    // how far that is from the nearest disc's centre (the tile wraps both ways).
    static bool DrawnOffDisc(BackdropTile tile, GunGround guns, Vector3 p, out float off, out int disc)
    {
        off = float.MaxValue; disc = -1;
        for (int c = 0; c < tile.RendererCount; c++)
        {
            var sr = tile.Copy(c);
            if (!sr.enabled) continue;
            var b = sr.bounds;
            if (p.x < b.min.x || p.x > b.max.x || p.y < b.min.y || p.y > b.max.y) continue;
            float tx = (p.x - b.min.x) / b.size.x * guns.TileW, ty = (b.max.y - p.y) / b.size.y * guns.TileH;
            for (int g = 0; g < guns.Discs.Length; g++)
            {
                float dx = Mathf.Abs(tx - guns.Discs[g].x); dx = Mathf.Min(dx, guns.TileW - dx);
                float dy = Mathf.Abs(ty - guns.Discs[g].y); dy = Mathf.Min(dy, guns.TileH - dy);
                float dd = Mathf.Sqrt(dx * dx + dy * dy);
                if (dd < off) { off = dd; disc = g; }
            }
            return disc >= 0;
        }
        return false;
    }

    const int GunReplayOffsets = 32;
    struct GunReplay { public int placed, seen, seedsInView, off, wet; public double at; public float speed; }

    // GroundCannons.Place over one pass, with the placement's own search (GroundCannons.GunSpot), from GunReplayOffsets travel offsets: the
    // three seeds at the dive's SeedAt (the ground drawn Blend(1, LowScale, Ease(SeedAt)) x), then one more in the rows just above the view
    // each time the newest has ridden below .7 x top (RetryTravel after a miss), cannons released below the view, the ground travelling at
    // the low pass's speed (ScrollVelocity(LowSpeed) x the mid's rate: the slowest it flies) for the rest of the dive and ThreatSeconds
    // (and a low boss world's denied climb and boss warning).
    // The fewest placed and seen (in view, hostile) over the offsets. The tile's travel is restored.
    static GunReplay ReplayGunPass(string world, BackdropSet set, BackdropDirector dir, GroundPlanner planner, float size, float rx, float ry)
    {
        var res = new GunReplay { placed = 99, seen = 99, seedsInView = 99 };
        float low = AltitudeTuning.LowScale(world);
        float gs = AltitudePass.Blend(1f, low, AltitudePass.Ease(GroundCannons.SeedAt));
        float diveLeft = AltitudeTuning.DiveSeconds * (1f - GroundCannons.SeedAt), passSeconds = diveLeft + AltitudeTuning.ThreatSeconds;
        // (a low boss world stays low and keeps placing through its denied climb and its boss warning, until the boss comes out)
        if (AltitudeTuning.LowBoss(world)) passSeconds += AltitudeTuning.StallRiseSeconds + AltitudeTuning.StallDropSeconds + AltitudeTuning.LowBossWarnSeconds;
        res.speed = WorldBackdrop.ScrollVelocity(AltitudeTuning.LowSpeed) * planner.Tile.layer.rate;
        float top0 = set.HalfHeight / gs, topLow = set.HalfHeight / low, halfWLow = set.HalfWidth / low;
        float xr0 = Mathf.Max(.2f, Mathf.Min(set.HalfWidth / gs - size, 2.3f)), xr1 = Mathf.Max(.2f, Mathf.Min(halfWLow - size, 2.3f));
        double travel0 = planner.Tile.travel, th = planner.Tile.TileHeight;
        var live = new List<Vector3>();     // x, gy (as float offset from the pass's start travel), id
        double start = 0;
        System.Func<float, double, bool> crowded = (cx, cy) =>
        {
            foreach (var c in live) { float dy = c.y - (float)(cy - start); if ((c.x - cx) * (c.x - cx) + dy * dy < GroundCannonTuning.MinSpacing * GroundCannonTuning.MinSpacing) return true; }
            return false;
        };
        var seen = new HashSet<int>();
        try
        {
            for (int j = 0; j < GunReplayOffsets; j++)
            {
                start = travel0 + j * th / GunReplayOffsets;
                planner.Tile.travel = start;
                live.Clear(); seen.Clear();
                int placed = 0, seedsInView = 0, turn = 0;
                System.Func<float, float, float, bool> put = (yLo, yHi, xr) =>
                {
                    float x; double gy; bool story;
                    var def = GroundCannonTuning.For(world, GroundCannonTuning.TypeAt(turn));
                    if (!GroundCannons.GunSpot(dir, planner, def, size, xr, planner.GroundY(yLo), planner.GroundY(yHi), crowded, out x, out gy, out story)) return false;
                    if (!dir.OnGunGround(x, gy, rx * .98f, ry * .98f)) res.off++;
                    if (world != "Desert" && planner.Match(x, gy, rx, ry, GroundClass.Water) > 0f) res.wet++;
                    live.Add(new Vector3(x, (float)(gy - start), placed));
                    placed++; turn++;
                    return true;
                };
                if (put(top0 * .12f, top0 * .42f, xr0)) seedsInView++;
                if (put(top0 * .5f, top0 * .82f, xr0)) seedsInView++;
                float edge = GroundCannonTuning.MaxSize * .7f;
                double retryAt = put(top0 + edge, top0 + edge + 1.6f, xr0) ? 0 : GroundCannons.RetryTravel;
                for (float t = 0f; t < passSeconds; t += .25f)
                {
                    float T = res.speed * t;
                    planner.Tile.travel = start + T;
                    float top = Mathf.Lerp(top0, topLow, t / diveLeft);
                    live.RemoveAll(c => c.y - T < -top - GroundCannonTuning.MaxSize);
                    float newest = float.NegativeInfinity;
                    foreach (var c in live)
                    {
                        newest = Mathf.Max(newest, c.y);
                        if (t >= diveLeft && Mathf.Abs(c.y - T) < top && Mathf.Abs(c.x) < halfWLow) seen.Add((int)c.z);
                    }
                    if (newest > T + top * .7f || T < retryAt || live.Count >= GroundCannonTuning.Pool) continue;
                    if (!put(top + edge, top + edge + 1.6f, xr1)) retryAt = T + GroundCannons.RetryTravel;
                }
                if (placed < res.placed || (placed == res.placed && seen.Count < res.seen)) res.at = j / (double)GunReplayOffsets;
                res.placed = Mathf.Min(res.placed, placed); res.seen = Mathf.Min(res.seen, seen.Count); res.seedsInView = Mathf.Min(res.seedsInView, seedsInView);
            }
        }
        finally { planner.Tile.travel = travel0; }
        return res;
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
        Check("PAUSE: no cannon is placed while the world stands still (" + placedBefore + " before the dive's pause, " + placedLow + " down low), no glint starts, no salvo fires, the shells hang (" +
              GroundCannons.Volley.Clock.ToString("0.00") + " s into the barrage)", nothingPlaced && flying && GroundCannons.Placed == placedLow && GroundCannons.Charges == charges &&
              GroundCannons.Volleys == volleys && GroundCannons.Volley.Clock == volleyClock);
        Time.timeScale = 1f;
        Check("a shell's hitbox is pooled with its slot and only a shell's is spent by a hit (a stray object is not)", !GroundCannons.SpendHitbox(new GameObject("~NotAShell")) &&
              TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs")).Contains("GroundCannons.SpendHitbox("));
        Check("under PAUSE a landing shell burns no other enemy (hostile fire runs on the world's clock)",
              TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Worlds/Altitude/GroundCannons.cs")).Contains("if (lethal && dt > 0f) Burn(i, s);"));
        GroundCannons.AllowOverride = null;
    }

    // ------------------------------------------------------------------ the turret follows the ship --

    // User, playtest 2026-11-30: "this cannon is not really following". Every turret turns after the ship (long guns and
    // tube batteries alike), at most TurretTurnRate, drawn in TurretSteps headings while it turns; only the turret turns; it
    // snaps onto the led point as it fires and every shell leaves its barrel's tip along the barrel; the turret kicks back
    // along the barrel as a shell leaves.
    static void TurretTracking(string world)
    {
        var wb = Fresh(world, 1);
        GroundCannons.ResetCounters();
        bool allow = true;
        GroundCannons.AllowOverride = () => allow;
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        float t = 0f;
        Vector2 shipAt = new Vector2(0f, -3.2f);
        bool sweep = true;
        var lastDeg = new Dictionary<string, float>();   // (by slot and ground place: a slot's objects are reused by the next cannon)
        int frames = 0, overRate = 0, offStep = 0, offDrawn = 0, salvos = 0, offMuzzle = 0, offBarrel = 0, offFrom = 0, unknownShooter = 0, kicks = 0, offKick = 0;
        int volleys = 0, offVolley = 0, multiTube = 0; string firstOffVolley = "";
        var perVolley = new int[256]; var volleyDelay = new float[256];
        // the shadows: every shell in flight has one, every frame, closing on it and darkening as it comes down
        int shadowFrames = 0, noShadow = 0, shadowOpens = 0, shadowFades = 0, shadowFarOff = 0, shadowLate = 0, lowFrames = 0, lowMissing = 0, lowLate = 0;
        var shadowSalvo = new int[GroundCannonTuning.MaxShells]; var shadowDist = new float[GroundCannonTuning.MaxShells]; var shadowAlpha = new float[GroundCannonTuning.MaxShells];
        int burstsWas = GroundCannons.Bursts, mostPuffs = 0;
        float maxKick = 0f, worstBarrel = 0f;
        var typesTurned = new HashSet<string>();
        int volleysWas = GroundCannons.Volleys;
        System.Action each = () =>
        {
            frames++;
            t += Dt;
            if (sweep) shipAt = new Vector2(1.9f * Mathf.Sin(t * .9f), -3.2f + .5f * Mathf.Sin(t * .37f));
            pilot.position = shipAt;
            bool fired = GroundCannons.Volleys != volleysWas;
            volleysWas = GroundCannons.Volleys;
            int shooter = -1;
            for (int i = 0; i < GroundCannonTuning.Pool; i++)
            {
                float deg, drawn; Vector3 muzzle; Transform turret;
                float x, rx, ry; double gy; Transform root; CannonDef d;
                if (!GroundCannons.TurretAt(i, out deg, out drawn, out muzzle, out turret) || !GroundCannons.CannonAt(i, out x, out gy, out rx, out ry, out root, out d)) continue;
                string id = i + "@" + gy.ToString("0.000");
                bool thisFired = fired && Vector2.Distance(muzzle, GroundCannons.LastMuzzle) < 1e-3f;
                if (thisFired) shooter = i;
                float prev;
                if (lastDeg.TryGetValue(id, out prev) && !thisFired && Mathf.Abs(Mathf.DeltaAngle(prev, deg)) > GroundCannonTuning.TurretTurnRate * Dt + 1e-2f) overRate++;
                lastDeg[id] = deg;
                if (Mathf.Abs(Mathf.DeltaAngle(prev, deg)) > .01f || Mathf.Abs(deg) > 1f) typesTurned.Add(d.name);
                // drawn: one of the stepped headings, or (glinting, locked) exactly its heading -- and the turret's transform is what is drawn
                bool stepped = Mathf.Abs(Mathf.DeltaAngle(drawn, GroundCannons.Stepped(drawn))) < 1e-2f && Mathf.Abs(Mathf.DeltaAngle(drawn, deg)) <= 180f / GroundCannonTuning.TurretSteps + 1e-2f;
                if (!stepped && Mathf.Abs(Mathf.DeltaAngle(drawn, deg)) > 1e-2f) offStep++;
                if (Mathf.Abs(Mathf.DeltaAngle(turret.eulerAngles.z, drawn + (d.ArtUp > 0f ? 0f : 180f))) > .05f) offDrawn++;   // (a battery's drawing faces down its cell)
                // the kick: straight back along the barrel, never more than RecoilKick
                Vector3 kick = turret.localPosition;
                if (kick.sqrMagnitude > 1e-8f)
                {
                    kicks++;
                    maxKick = Mathf.Max(maxKick, kick.magnitude);
                    Vector3 barrel = Quaternion.Euler(0f, 0f, drawn) * Vector3.up;
                    if (Vector3.Dot(kick.normalized, barrel) > -.999f || kick.magnitude > GroundCannonTuning.RecoilKick + 1e-4f) offKick++;
                }
                if (thisFired)
                {
                    // the salvo: the muzzle at the barrel's tip, the barrel on the led point, every shell from that tip
                    salvos++;
                    float reach = d.Muzzle * root.lossyScale.y;
                    Vector2 fromPivot = (Vector2)(muzzle - root.position);
                    if (Mathf.Abs(fromPivot.magnitude - reach) > 1e-3f || Mathf.Abs(Mathf.DeltaAngle(GroundCannons.Heading(fromPivot, 0f), deg)) > .1f) offMuzzle++;
                    float off = Mathf.Abs(Mathf.DeltaAngle(GroundCannons.Heading(GroundCannons.LastAim - (Vector2)root.position, 0f), deg));
                    worstBarrel = Mathf.Max(worstBarrel, off);
                    if (off > .5f || Mathf.Abs(Mathf.DeltaAngle(GroundCannons.LastHeading, deg)) > 1e-3f || Mathf.Abs(Mathf.DeltaAngle(drawn, deg)) > 1e-3f) offBarrel++;
                }
            }
            {
                var all = GroundCannons.Volley.shells;
                for (int k = 0; k < all.Length; k++)
                {
                    var sh = all[k];
                    if (!sh.on || !sh.Launched || sh.spent || sh.age >= sh.flight || sh.age < Dt) continue;
                    shadowFrames++;
                    // THE LOW LOOK: on every shell low over the ground, gone from every one near the ship
                    if (sh.parent < 0 && sh.U <= GroundCannonTuning.LowFullUntil) { lowFrames++; if (GroundCannons.LowLookOf(k) < .99f) lowMissing++; }
                    if (sh.parent < 0 && !sh.harmless && sh.U >= GroundCannonTuning.LowGoneAt && GroundCannons.LowLookOf(k) > 0f) lowLate++;
                    Vector3 sAt; float sA;
                    if (!GroundCannons.ShadowOf(k, out sAt, out sA)) { noShadow++; continue; }
                    float h = sh.U;   // (the share of its way: the slow rise)
                    Vector2 drawnAt = Vector2.LerpUnclamped(sh.from, sh.target, CannonVolley.Path(h));
                    float dist = Vector2.Distance(sAt, drawnAt);
                    if (dist > GroundCannonTuning.ShadowFar + 1e-3f) shadowFarOff++;
                    if (h >= .97f && dist > GroundCannonTuning.ShadowFar * .05f) shadowLate++;
                    if (shadowSalvo[k] == sh.salvo + 1)
                    {
                        if (dist > shadowDist[k] + 1e-4f) shadowOpens++;
                        if (sA < shadowAlpha[k] - 1e-4f) shadowFades++;
                    }
                    shadowSalvo[k] = sh.salvo + 1; shadowDist[k] = dist; shadowAlpha[k] = sA;
                }
                mostPuffs = Mathf.Max(mostPuffs, GroundCannons.PuffsLive);
            }
            if (fired)
            {
                if (shooter < 0) unknownShooter++;
                var shells = GroundCannons.Volley.shells;
                int salvo = GroundCannons.Volley.Salvos;
                float x0, rx0, ry0; double gy0; Transform root0; CannonDef d0;
                int tubes = shooter >= 0 && GroundCannons.CannonAt(shooter, out x0, out gy0, out rx0, out ry0, out root0, out d0) ? d0.Tubes : -1;
                System.Array.Clear(perVolley, 0, perVolley.Length);
                int most = -1;
                for (int k = 0; k < shells.Length; k++)
                {
                    var sh = shells[k];
                    if (!sh.on || sh.salvo != salvo || sh.parent >= 0) continue;
                    // every shell from ITS tube's mouth, all of a volley at once
                    if (shooter < 0 || Vector2.Distance(sh.from, GroundCannons.TubeMouth(shooter, sh.tube)) > 1e-4f || sh.tube >= Mathf.Max(1, tubes)) offFrom++;
                    if (perVolley[sh.volley]++ == 0) volleyDelay[sh.volley] = sh.delay;
                    else if (Mathf.Abs(volleyDelay[sh.volley] - sh.delay) > 1e-5f) offFrom++;
                    most = Mathf.Max(most, sh.volley);
                }
                if (tubes > 1) multiTube++;
                for (int vI = 0; vI <= most && !GroundCannons.Volley.Full; vI++)   // (a full pool: its last volley may be short)
                {
                    volleys++;
                    if (perVolley[vI] != tubes || GroundCannons.LastTubes != tubes) { offVolley++; if (firstOffVolley == "") firstOffVolley = perVolley[vI] + " of " + tubes + " tubes"; }
                }
            }
        };
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 14f, each);
        Check(world + ": turrets turn after the ship -- " + typesTurned.Count + " of the world's types seen turning (" + string.Join(", ", typesTurned) + "), never faster than " + GroundCannonTuning.TurretTurnRate +
              " deg/s outside the snap as it fires (" + overRate + " frames over)", typesTurned.Count >= 2 && overRate == 0 && frames > 0);
        Check(world + ": drawn in " + GroundCannonTuning.TurretSteps + " stepped headings while turning, at its exact heading only while it glints and fires (" + offStep + " off), the turret's transform as drawn (" + offDrawn + ")",
              offStep == 0 && offDrawn == 0);
        Check(world + ": " + salvos + " salvos, each fired with the barrel snapped onto the led point (worst " + worstBarrel.ToString("0.000") + " deg; " + offBarrel + " off), from the barrel's tip (" + offMuzzle +
              " off), every shell leaving its own tube's mouth there, a volley's all at once (" + offFrom + " off; " + unknownShooter + " salvos from no turret)", salvos >= 2 && offBarrel == 0 && offMuzzle == 0 && offFrom == 0 && unknownShooter == 0);
        Check(world + ": every cannon fires like its art -- " + volleys + " volleys, each ONE shell from every tube at once (" + offVolley + " off" + (firstOffVolley != "" ? ": " + firstOffVolley : "") + "; " + multiTube + " salvos from multi-tube batteries)",
              volleys > 0 && offVolley == 0);   // (1.3.0: with the gravity run's gun placed second, a world's batteries may not fire in the window; multiTube is reported)
        Check(world + ": a shadow under every shell the whole flight (" + shadowFrames + " shell-frames, " + noShadow + " without one), never more than ShadowFar off (" + shadowFarOff + "), closing on it (" + shadowOpens +
              " frames it opened) and darkening (" + shadowFades + " it faded) as it comes down, under it at the end (" + shadowLate + " off)",
              shadowFrames > 100 && noShadow == 0 && shadowFarOff == 0 && shadowOpens == 0 && shadowFades == 0 && shadowLate == 0);
        Check(world + ": the low look (ink outline, core, halo) on every shell low over the ground (" + lowFrames + " shell-frames, " + lowMissing + " without it) and on none near the ship (" + lowLate + ")",
              lowFrames > 20 && lowMissing == 0 && lowLate == 0);
        Check(world + ": airbursts go off in the air (" + (GroundCannons.Bursts - burstsWas) + "), each a smoke puff that hangs (up to " + mostPuffs + " at once, of a pool of " + GroundCannonTuning.Puffs + ")",
              GroundCannons.Bursts > burstsWas && mostPuffs > 0 && mostPuffs <= GroundCannonTuning.Puffs);
        Check(world + ": the turret kicks back along the barrel as a shell leaves (" + kicks + " frames, up to " + maxKick.ToString("0.000") + " of " + GroundCannonTuning.RecoilKick + "; " + offKick + " off the barrel)",
              kicks > 0 && maxKick > GroundCannonTuning.RecoilKick * .5f && offKick == 0);
        // CONVERGENCE: the guns hold fire, the ship holds still -- every turret comes round onto it
        allow = false; sweep = false;
        shipAt = new Vector2(-1.6f, -2.6f);
        var standing = new HashSet<string>();
        for (int i = 0; i < GroundCannonTuning.Pool; i++)
        {
            float x, rx, ry; double gy; Transform root; CannonDef d;
            if (GroundCannons.CannonAt(i, out x, out gy, out rx, out ry, out root, out d)) standing.Add(i + "@" + gy.ToString("0.000"));
        }
        StepLive(wb, 3f, each);
        int on = 0, unconverged = 0; float worst = 0f;
        for (int i = 0; i < GroundCannonTuning.Pool; i++)
        {
            float deg, drawn; Vector3 muzzle; Transform turret;
            float x, rx, ry; double gy; Transform root; CannonDef d;
            if (!GroundCannons.TurretAt(i, out deg, out drawn, out muzzle, out turret) || !GroundCannons.CannonAt(i, out x, out gy, out rx, out ry, out root, out d)) continue;
            if (!standing.Contains(i + "@" + gy.ToString("0.000"))) continue;   // (one placed during the hold has had less time)
            on++;
            float off = Mathf.Abs(Mathf.DeltaAngle(GroundCannons.Heading(shipAt - (Vector2)root.position, 0f), deg));
            worst = Mathf.Max(worst, off);
            if (off > 1.5f || Mathf.Abs(Mathf.DeltaAngle(drawn, deg)) > 180f / GroundCannonTuning.TurretSteps + 1e-2f) unconverged++;
        }
        Check(world + ": with the ship holding still, every turret (" + on + ") comes round onto it (worst " + worst.ToString("0.00") + " deg; " + unconverged + " not)", on >= 2 && unconverged == 0);
        GroundCannons.AllowOverride = null;
    }

    // ------------------------------------------------------------------ a shot-down elite crashes onto a cannon --

    // The camera's view (world), shrunk by `inset`: is `p` inside it?
    static bool InView(Vector2 p, float inset = 0f)
    {
        var cam = Camera.main;
        float halfH = cam.orthographicSize - inset, halfW = cam.orthographicSize * cam.aspect - inset;
        Vector2 c = cam.transform.position;
        return Mathf.Abs(p.x - c.x) < halfW && Mathf.Abs(p.y - c.y) < halfH;
    }

    // A live, unwrecked cannon on screen (not `not`), else -1.
    static int OnScreenCannon(int not = -1)
    {
        for (int i = 0; i < GroundCannonTuning.Pool; i++)
        {
            if (i == not || GroundCannons.IsWrecked(i) || GroundCannons.ShotsOf(i) < 0) continue;
            if (InView(GroundCannons.CannonPoint(i), .2f)) return i;
        }
        return -1;
    }
    static int LiveOnScreen(float inset)
    {
        int n = 0;
        for (int i = 0; i < GroundCannonTuning.Pool; i++)
            if (GroundCannons.ShotsOf(i) >= 0 && !GroundCannons.IsWrecked(i) && InView(GroundCannons.CannonPoint(i), inset)) n++;
        return n;
    }

    // The rule before 2026-11-30 (WreckSeconds .95, WreckReach 1.7 round where it would fall on its own), kept here only to
    // measure how rarely it found a cannon: a live faded-in cannon on screen within 1.7 u of (at + .35 x its velocity, .7 down).
    static bool LegacyHit(Vector2 at, Vector2 vel)
    {
        if (GroundCannons.ActiveCannons == 0) return false;
        Vector2 fall = at + vel * .35f + new Vector2(0f, -.7f);
        for (int i = 0; i < GroundCannonTuning.Pool; i++)
        {
            if (GroundCannons.ShotsOf(i) < 0 || GroundCannons.IsWrecked(i)) continue;
            Vector2 p = GroundCannons.CannonPoint(i);
            if (InView(p) && Vector2.Distance(p, fall) <= 1.7f) return true;
        }
        return false;
    }

    // Lets wreck `slot` fall, sampling it as drawn: how much its drawn size shrank (last / first), how far it spun, the
    // farthest it bowed off the straight line from where it was shot down to where it landed, whether it burned and smoked
    // all the way, and how long it was in the air.
    struct FallLook { public float first, last, spun, bow, seconds, minTrail; public bool shrinks, burned; public int frames; }
    static FallLook WatchFall(WorldBackdrop wb, int slot, Vector2 from)
    {
        var look = new FallLook { shrinks = true, burned = true, minTrail = 999f };
        var path = new List<Vector2>();
        float lastDrawn = -1f, lastDeg = 0f, t = 0f;
        bool seen = false;
        for (int f = 0; f < 400; f++)
        {
            Vector2 at; float drawn, deg; bool burning;
            if (!GroundCannons.WreckDrawn(slot, out at, out drawn, out deg, out burning)) { if (seen) break; Frame(wb); t += Dt; continue; }
            if (!seen) { look.first = drawn; lastDeg = deg; seen = true; }
            else
            {
                if (drawn > lastDrawn + 1e-4f) look.shrinks = false;
                look.spun += Mathf.Abs(Mathf.DeltaAngle(lastDeg, deg));
                lastDeg = deg;
                if (look.frames > 30) look.minTrail = Mathf.Min(look.minTrail, GroundCannons.TrailLive);
            }
            if (!burning) look.burned = false;
            lastDrawn = drawn; look.last = drawn;
            path.Add(at);
            look.frames++;
            Frame(wb); t += Dt;
        }
        look.seconds = look.frames * Dt;
        if (path.Count > 2)
        {
            Vector2 a = from, b = path[path.Count - 1], d = (b - a).normalized;
            foreach (var p in path) look.bow = Mathf.Max(look.bow, Mathf.Abs(d.x * (p - a).y - d.y * (p - a).x));
        }
        return look;
    }

    static void WreckCrash(string world)
    {
        var wb = Fresh(world, 1);
        GroundCannons.ResetCounters();
        GroundCannons.CannonKillChanceOverride = () => 1f;   // (where a wreck goes and how it lands; the odds: WreckChance)
        bool allow = true;
        GroundCannons.AllowOverride = () => allow;
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        pilot.position = new Vector2(0f, -3.2f);
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 3f);
        int pick = OnScreenCannon();
        Check(world + ": a cannon on screen to bring a wreck down on (" + pick + ")", pick >= 0);
        if (pick < 0) { GroundCannons.AllowOverride = null; return; }

        // shot down FAR from every cannon (the old rule's 1.7 u reach would have found none): it still goes for the nearest on
        // screen, and it reads -- it shrinks away, spins, burns and smokes all the way, curves in, and takes its time
        Vector2 p = GroundCannons.CannonPoint(pick);
        Vector2 from = new Vector2(p.x > 0f ? -2f : 2f, Camera.main.transform.position.y + 3.6f);
        int expect = GroundCannons.WreckTargetFor(from);
        int wrecked = GroundCannons.CannonsWrecked;
        bool legacy = LegacyHit(from, Vector2.zero);
        int target = GroundCannons.CrashForTests(from, Vector2.zero, 1.5f);
        int slot = GroundCannons.WreckSlotFlying;
        var look = WatchFall(wb, slot, from);
        StepLive(wb, .1f);
        Check(world + ": a wreck shot down far from every cannon (" + (legacy ? "the old rule DID reach one" : "out of the old rule's reach") + ") still goes for the nearest on screen: onto cannon " + target + " (expected " + expect +
              ") and wrecks it (" + GroundCannons.IsWrecked(target) + "; " + (GroundCannons.CannonsWrecked - wrecked) + " wrecked)",
              target >= 0 && target == expect && GroundCannons.IsWrecked(target) && GroundCannons.CannonsWrecked == wrecked + 1 && GroundCannons.WrecksFlying == 0);
        Check(world + ": the fall READS -- " + look.seconds.ToString("0.00") + " s in the air (WreckSeconds " + GroundCannonTuning.WreckSeconds + "), shrinking all the way (" + look.shrinks + ") from " + look.first.ToString("0.00") + " to " +
              look.last.ToString("0.00") + " u (" + (look.last / Mathf.Max(.01f, look.first)).ToString("0.00") + "x), spinning " + look.spun.ToString("0") + " deg, burning all the way (" + look.burned + "), " +
              look.minTrail + "+ smoke puffs behind it, bowed " + look.bow.ToString("0.00") + " u off the straight line",
              look.seconds >= 1.4f && look.seconds <= 1.85f && look.shrinks && look.last < look.first * .45f && look.spun >= 300f && look.burned && look.minTrail >= 12 && look.bow >= .3f);
        Check(world + ": the cannon it hit is charred, knocked askew (" + GroundCannons.CannonTilt(target).ToString("0.0") + " deg) and scorched round (alpha " + GroundCannons.ScorchAlpha(target).ToString("0.00") + "), smoking (" +
              GroundCannons.TrailLive + " puffs)",
              Mathf.Abs(GroundCannons.CannonTilt(target) - GroundCannonTuning.WreckTilt) < .5f && GroundCannons.ScorchAlpha(target) > .5f && GroundCannons.TrailLive > 0);

        // dead for the rest of the pass: it never fires or turns again, while the others carry on
        pick = target;
        int shots = GroundCannons.ShotsOf(pick);
        float deg0, drawn0; Vector3 m0; Transform t0;
        GroundCannons.TurretAt(pick, out deg0, out drawn0, out m0, out t0);
        float z0 = t0 != null ? t0.eulerAngles.z : 0f;
        int volleys = GroundCannons.Volleys, fired = 0, turned = 0, frames = 0, smoking = 0;
        System.Action watch = () =>
        {
            if (GroundCannons.ShotsOf(pick) < 0) return;   // (scrolled off)
            frames++;
            if (GroundCannons.ShotsOf(pick) != shots) fired++;
            if (GroundCannons.TrailLive > 0) smoking++;
            float deg, drawn; Vector3 m; Transform tr;
            if (GroundCannons.TurretAt(pick, out deg, out drawn, out m, out tr) && (Mathf.Abs(Mathf.DeltaAngle(deg, deg0)) > 1e-3f || (tr != null && Mathf.Abs(Mathf.DeltaAngle(tr.eulerAngles.z, z0)) > 1e-3f))) turned++;
        };
        StepLive(wb, 8f, watch);
        // (the others fire when one is in view and its spell comes round: which cannons stand where rides on the shared cannon
        // rng, so on some runs none is in view in the first 8 s -- watch on, up to 12 s more, until one fires)
        for (float more = 0f; more < 12f && GroundCannons.Volleys == volleys; more += Dt) StepLive(wb, Dt, watch);
        Check(world + ": the wrecked cannon never fires again (" + fired + " frames it did) nor turns (" + turned + "), smoking " + smoking + " of " + frames + " frames, while the others fire " + (GroundCannons.Volleys - volleys) + " salvos",
              frames > 0 && fired == 0 && turned == 0 && smoking == frames && GroundCannons.Volleys > volleys);

        // THE REAL PATH: the pilot shoots elites down -- every one with a live cannon on screen goes down onto one and kills it,
        // from wherever it was shot down; its own death stays small (no debris: the hull is what falls)
        var spots = new[] { new Vector2(-1.9f, 3.4f), new Vector2(1.8f, 1.2f), new Vector2(0f, -1.6f), new Vector2(-1.5f, .2f) };
        int kills = 0, onto = 0, landed = 0, smallDeaths = 0, offered = 0;
        foreach (var s in spots)
        {
            Vector2 at = (Vector2)Camera.main.transform.position + s;
            int want = GroundCannons.WreckTargetFor(at);
            if (want < 0 || OnScreenCannon() < 0) break;
            offered++;
            var e = EliteShip.CreateInPlay(BaseEliteDefs.For("gunship"), at);
            e.AttackCooldown = 99f;
            int flying = GroundCannons.WrecksFlying;
            var shot = e;
            for (int n = 0; n < 12 && e != null && e.State != EliteState.Dead; n++)
            {
                e.transform.position = at;
                e.Velocity = Vector2.zero;
                e.TakeHit(EliteDamage.PlayerWeapon, e.Position);
                for (int i = 0; i < 90 && e != null && e.State != EliteState.Dead; i++) EliteSystem.Step(Dt);
            }
            kills++;
            int got = GroundCannons.LastWreckTarget;
            if (GroundCannons.WrecksFlying == flying + 1 && got == want) onto++;
            if (GroundCannons.Falls(shot)) smallDeaths++;   // (EliteDeath: no break-up, no debris, no death strip)
            int wreckedBefore = GroundCannons.CannonsWrecked;
            StepLive(wb, GroundCannonTuning.WreckSeconds + .15f);
            if (got >= 0 && GroundCannons.IsWrecked(got) && GroundCannons.CannonsWrecked == wreckedBefore + 1) landed++;
        }
        Check(world + ": PILOT KILLS WITH A CANNON ON SCREEN -- " + kills + " shot down from all over the screen, " + onto + " went down onto the nearest cannon, " + landed + " landed on it and disabled it; " + smallDeaths + " died small (the hull is what falls)",
              kills >= 1 && kills == offered && onto == kills && landed == kills && smallDeaths == kills);

        // NOT THE PILOT'S KILLS: a shell's, a rail's, a crash's -- no wreck comes down
        int started = GroundCannons.WrecksStarted;
        foreach (var cause in new[] { EliteDamage.FriendlyFire, EliteDamage.Rail, EliteDamage.Crash })
        {
            Vector2 at = (Vector2)Camera.main.transform.position + new Vector2(.5f, 2f);
            var e = EliteShip.CreateInPlay(BaseEliteDefs.For("gunship"), at);
            e.AttackCooldown = 99f;
            e.ForceDie(cause);
        }
        Check(world + ": an elite killed by hostile fire, a rail or a crash brings no wreck down (" + (GroundCannons.WrecksStarted - started) + " started)", GroundCannons.WrecksStarted == started);

        // NO CANNON ON SCREEN: wreck every one in view, then a pilot kill crashes on open ground
        allow = false;
        for (int n = 0; n < 14 && GroundCannons.WreckTargetFor(Camera.main.transform.position) >= 0; n++)
        {
            GroundCannons.CrashForTests(Camera.main.transform.position, Vector2.zero);
            StepLive(wb, GroundCannonTuning.WreckSeconds + .1f);
        }
        int liveInView = LiveOnScreen(.1f);
        int ground = GroundCannons.WreckGroundCrashes; wrecked = GroundCannons.CannonsWrecked;
        Vector2 there = (Vector2)Camera.main.transform.position + new Vector2(.8f, 1.5f);
        var last = EliteShip.CreateInPlay(BaseEliteDefs.For("gunship"), there);
        last.AttackCooldown = 99f;
        int fly0 = GroundCannons.WrecksFlying;
        last.ForceDie(EliteDamage.PlayerWeapon);
        int aimed = GroundCannons.LastWreckTarget;
        bool fell = GroundCannons.WrecksFlying == fly0 + 1;
        StepLive(wb, GroundCannonTuning.WreckSeconds + .15f);
        Check(world + ": with no live cannon on screen (" + liveInView + " in view) a pilot's kill still falls (" + fell + ") but onto no cannon (" + aimed + "): it crashes on open ground (" + (GroundCannons.WreckGroundCrashes - ground) + "), wrecking nothing",
              liveInView == 0 && fell && aimed == -1 && GroundCannons.WreckGroundCrashes == ground + 1 && GroundCannons.CannonsWrecked == wrecked);
        // a fall allocates nothing: the wreck, its fire, its smoke and the bursts, stepped (warm first)
        GroundCannons.CrashForTests(new Vector2(0f, 3f), new Vector2(1f, 0f));
        for (int i = 0; i < 10; i++) GroundCannons.StepWrecksForTests(Dt);
        long before = System.GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 60; i++) GroundCannons.StepWrecksForTests(Dt);
        long used = System.GC.GetAllocatedBytesForCurrentThread() - before;
        Check(world + ": a falling wreck, its fire and its smoke allocate nothing over 60 frames (" + used + " B)", used == 0);
        StepLive(wb, GroundCannonTuning.WreckSeconds);

        EliteSystem.Clear();
        GroundCannons.AllowOverride = null;
        GroundCannons.CannonKillChanceOverride = null;
    }

    // THE WRECK'S ODDS (user, 2026-12-13: "killing elites on low rides gives about 30 - 50 % chance to kill a cannon on the floor
    // vs guaranteed"). The chance is a named knob inside 30-50%; over many seeded rolls the rate falls inside the band; and in the
    // real low pass, real pilot kills with a cannon on screen: a hit still goes down onto the nearest and disables it exactly as
    // before, a miss still falls (small death, burning) but onto open ground, and its cannon lives on, untouched.
    static void WreckChance(string world)
    {
        float chance = GroundCannonTuning.EliteCannonKillChance;
        Check("the elite-onto-cannon chance is a named knob between 30% and 50% (" + chance + ")", chance >= .30f && chance <= .50f);
        Check("with no override the live chance is the knob", GroundCannons.CannonKillChanceOverride == null && Mathf.Approximately(GroundCannons.CannonKillChance, chance));
        // the rate over many seeded rolls, several seeds (the same stream and roll the real kill uses)
        int[] seeds = { 1, 7, 42, 2026, 90210 };
        const int Rolls = 400;
        bool inBand = true; string rates = "";
        foreach (int seed in seeds)
        {
            GroundCannons.SeedWreckRoll(seed);
            GroundCannons.ResetWreckRollCounters();
            int hits = 0;
            for (int i = 0; i < Rolls; i++) if (GroundCannons.RollCannonKillForTests()) hits++;
            float rate = hits / (float)Rolls;
            rates += " " + seed + ":" + (rate * 100f).ToString("0.0") + "%";
            inBand &= rate >= .30f && rate <= .50f && GroundCannons.WreckRolls == Rolls && GroundCannons.WreckRollMisses == Rolls - hits;
        }
        Check(world + ": over " + Rolls + " seeded kills a seed, the cannon-kill rate stays inside 30-50% (" + rates.Trim() + ")", inBand);
        GroundCannons.SeedWreckRoll(5);
        bool first = GroundCannons.RollCannonKillForTests(), second = GroundCannons.RollCannonKillForTests();
        GroundCannons.SeedWreckRoll(5);
        Check("the roll is deterministic under a seed", GroundCannons.RollCannonKillForTests() == first && GroundCannons.RollCannonKillForTests() == second);

        // the real low pass, real kills
        var wb = Fresh(world, 1);
        GroundCannons.ResetCounters();
        GroundCannons.AllowOverride = () => false;   // (the guns hold: the wrecks are the subject)
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        pilot.position = new Vector2(0f, -3.2f);
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 3f);
        GroundCannons.SeedWreckRoll(1234);
        GroundCannons.ResetWreckRollCounters();
        var spots = new[] { new Vector2(-1.9f, 3.4f), new Vector2(1.8f, 1.2f), new Vector2(0f, -1.6f), new Vector2(-1.5f, .2f), new Vector2(1.2f, 2.6f) };
        int kills = 0, hit = 0, miss = 0, hitOk = 0, missOk = 0, fellAll = 0, small = 0;
        string detail = "";
        float until = plan.climbAt - AltitudeTuning.WindDownSeconds - 1f;
        for (int k = 0; kills < 16 && clock < until; k++)
        {
            Vector2 at = (Vector2)Camera.main.transform.position + spots[k % spots.Length];
            int want = GroundCannons.WreckTargetFor(at);
            if (want < 0) { StepLive(wb, .5f); continue; }   // (no live cannon on screen: fly on until one comes)
            float tilt0 = GroundCannons.CannonTilt(want);
            int wrecked0 = GroundCannons.CannonsWrecked, ground0 = GroundCannons.WreckGroundCrashes, flying0 = GroundCannons.WrecksFlying, rolls0 = GroundCannons.WreckRolls;
            var e = EliteShip.CreateInPlay(BaseEliteDefs.For("gunship"), at);
            e.AttackCooldown = 99f;
            e.ForceDie(EliteDamage.PlayerWeapon);
            kills++;
            int got = GroundCannons.LastWreckTarget;
            bool fell = GroundCannons.WrecksFlying == flying0 + 1 && GroundCannons.WreckRolls == rolls0 + 1;
            if (fell) fellAll++;
            if (GroundCannons.Falls(e)) small++;
            StepLive(wb, GroundCannonTuning.WreckSeconds + .15f);
            if (got >= 0)
            {
                hit++;
                // as before: onto the nearest, disabled -- charred, knocked askew
                if (got == want && GroundCannons.IsWrecked(got) && GroundCannons.CannonsWrecked == wrecked0 + 1 &&
                    Mathf.Abs(GroundCannons.CannonTilt(got) - GroundCannonTuning.WreckTilt) < .5f) hitOk++;
                detail += " H" + got;
            }
            else
            {
                miss++;
                // missed: down on open ground, nothing wrecked, the cannon as it was
                if (!GroundCannons.IsWrecked(want) && GroundCannons.CannonsWrecked == wrecked0 && GroundCannons.WreckGroundCrashes == ground0 + 1 &&
                    Mathf.Abs(Mathf.DeltaAngle(GroundCannons.CannonTilt(want), tilt0)) < .5f) missOk++;
                detail += " M" + want;
            }
        }
        Check(world + ": REAL KILLS ON THE LOW PASS -- " + kills + " pilot kills with a cannon on screen, every one rolled and fell (" + fellAll + "), died small (" + small + "); " + hit + " hits (" + hitOk + " onto the nearest and disabled it, as before), " +
              miss + " misses (" + missOk + " crashed on open ground, the cannon alive and untouched):" + detail,
              kills >= 8 && fellAll == kills && small == kills && hit >= 1 && miss >= 1 && hitOk == hit && missOk == miss && hit + miss == kills &&
              GroundCannons.WreckRolls == kills && GroundCannons.WreckRollMisses == miss);
        EliteSystem.Clear();
        GroundCannons.AllowOverride = null;
    }

    // HOW OFTEN: the real low pass with its dogfight, the pilot shooting each elite down once it has been on the board a
    // while. At every kill: was a live cannon on screen, would the OLD rule have brought the wreck down on one, and did the
    // new one (and did it land and disable it)? And, sampled every tenth of a second over every elite on the board: the
    // same question for a kill at that moment. Logged with [LOWPASS] ODDS for the diagnosis.
    static void WreckOdds(string world)
    {
        var wb = Fresh(world, 1);
        int wi = WorldIndex(world);
        EliteDirector.WorldOverride = wi;
        EliteDogfight.EligibleOverride = w => w == wi;
        EliteDogfight.ResetCounters();
        GroundCannons.ResetCounters();
        GroundCannons.AllowOverride = () => true;
        GroundCannons.CannonKillChanceOverride = () => 1f;   // (how often a cannon is on screen to go for; the roll itself: WreckChance)
        RunScore.EndRun(RunScore.RunId);
        RunScore.BeginRun(true, false);
        Random.InitState(4242);
        var director = new GameObject("~EliteDirector").AddComponent<EliteDirector>();
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        pilot.position = new Vector2(0f, -3.2f);
        var onBoard = new Dictionary<EliteShip, float>();
        int kills = 0, killsWithCannon = 0, legacyKills = 0, newKills = 0, samples = 0, sampleCannon = 0, sampleLegacy = 0, sampleNew = 0, frame = 0;
        int startedAt = GroundCannons.WrecksStarted, wreckedAt = GroundCannons.CannonsWrecked;
        const float KillAfter = 1.6f;
        System.Action each = () =>
        {
            frame++;
            director.Tick(Dt);
            EliteSystem.Step(Dt);
            var ships = EliteShip.Live;
            for (int i = ships.Count - 1; i >= 0; i--)
            {
                var e = ships[i];
                if (e == null || e.State == EliteState.Dead || !e.InPlay || !InView(e.Position)) continue;
                float on; onBoard.TryGetValue(e, out on);
                on += Dt;
                onBoard[e] = on;
                bool any = OnScreenCannon() >= 0, legacy = LegacyHit(e.Position, e.Velocity), now = GroundCannons.WreckTargetFor(e.Position) >= 0;
                if (frame % 6 == 0) { samples++; if (any) sampleCannon++; if (legacy) sampleLegacy++; if (now) sampleNew++; }
                if (on < KillAfter || !AltitudeChange.Hostile) continue;
                // the pilot's shot: it goes down now
                kills++;
                if (any) killsWithCannon++;
                if (legacy) legacyKills++;
                e.ForceDie(EliteDamage.PlayerWeapon);
                if (GroundCannons.LastWreckTarget >= 0) newKills++;
                break;   // (one a frame: the list changes under a kill)
            }
        };
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + .3f, each);
        float hostileFor = plan.climbAt - AltitudeTuning.WindDownSeconds - clock - .1f;
        if (!TestHarness.FullLane) hostileFor = Mathf.Min(hostileFor, 30f);
        StepLive(wb, hostileFor, each);
        StepLive(wb, GroundCannonTuning.WreckSeconds + .2f, each);
        int wrecksDown = GroundCannons.CannonsWrecked - wreckedAt;
        System.Func<int, int, string> pct = (a, b) => b > 0 ? (100f * a / b).ToString("0") + "%" : "-";
        Debug.Log("[LOWPASS] ODDS " + world + ": " + kills + " pilot kills in the pass (" + killsWithCannon + " with a live cannon on screen): the OLD rule would have crashed " + legacyKills + " onto a cannon (" + pct(legacyKills, kills) +
                  "), the new one did " + newKills + " (" + pct(newKills, kills) + "), " + wrecksDown + " cannons disabled. Sampled over " + samples + " elite-moments on the board: a cannon on screen " + pct(sampleCannon, samples) +
                  ", old rule in reach " + pct(sampleLegacy, samples) + ", new rule " + pct(sampleNew, samples));
        Check(world + ": over the real pass every pilot kill with a live cannon on screen crashed onto one (" + newKills + " of " + killsWithCannon + ", " + kills + " kills; the old rule: " + legacyKills + ") and they all landed (" + wrecksDown + " disabled)",
              kills >= 2 && killsWithCannon >= 1 && newKills >= killsWithCannon && wrecksDown >= 1 && wrecksDown <= newKills && GroundCannons.WrecksStarted - startedAt == kills);
        RunScore.EndRun(RunScore.RunId);
        EliteDirector.WorldOverride = -1;
        EliteDogfight.EligibleOverride = null;
        GroundCannons.AllowOverride = null;
        GroundCannons.CannonKillChanceOverride = null;
        Object.DestroyImmediate(director.gameObject);
        EliteSystem.Clear();
    }

    // ------------------------------------------------------------------ the boom comes late --

    static void Frame(WorldBackdrop wb)
    {
        wb.Step(Dt);
        clock += Dt * Time.timeScale;
        secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock);
    }

    // The live cannons whose muzzle flash is drawn right now.
    static int FlashesOn()
    {
        int n = 0;
        for (int i = 0; i < GroundCannonTuning.Pool; i++)
        {
            float x, rx, ry; double gy; Transform root; CannonDef d;
            if (!GroundCannons.CannonAt(i, out x, out gy, out rx, out ry, out root, out d)) continue;
            var f = root.Find("Turret/Flash");
            if (f != null && f.GetComponent<SpriteRenderer>().enabled) n++;
        }
        return n;
    }

    // Shells of the live pool that left a MUZZLE since the last call (not a flak's fragments: they leave from the split).
    static int MuzzleLaunches(bool[] wasOn, float[] wasAge, int[] wasSalvo)
    {
        var shells = GroundCannons.Volley.shells;
        int n = 0;
        for (int i = 0; i < shells.Length; i++)
        {
            var s = shells[i];
            bool before = wasOn[i] && wasSalvo[i] == s.salvo && wasAge[i] >= 0f;
            if (s.on && s.parent < 0 && s.Launched && !before) n++;
            wasOn[i] = s.on; wasAge[i] = s.age; wasSalvo[i] = s.salvo;
        }
        return n;
    }

    static void DelayedBoom()
    {
        var wb = Fresh("Ember", 1);
        GroundCannons.ResetCounters();
        AltitudeSfx.ResetCounters();
        GroundCannons.AllowOverride = () => true;
        var plan = AltitudeTuning.For("Ember");
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + .3f);
        int n = GroundCannonTuning.MaxShells;
        var wasOn = new bool[n]; var wasAge = new float[n]; var wasSalvo = new int[n];
        MuzzleLaunches(wasOn, wasAge, wasSalvo);
        int launches = 0, queued0 = GroundCannons.BoomsQueued, lastQueued = queued0, booms0 = AltitudeSfx.Booms, unlit = 0, pendingFlash = -1;
        int firstQueued = -1, firstBoom = -1; float firstDelay = 0f, minDelay = 99f, maxDelay = 0f, rumble = 0f;
        for (int f = 0; f < 60 * 5; f++)
        {
            Frame(wb);
            int launched = MuzzleLaunches(wasOn, wasAge, wasSalvo);
            launches += launched;
            int q = GroundCannons.BoomsQueued;
            if (q > lastQueued)
            {
                minDelay = Mathf.Min(minDelay, GroundCannons.LastBoomDelay); maxDelay = Mathf.Max(maxDelay, GroundCannons.LastBoomDelay);
                if (firstQueued < 0) { firstQueued = f; firstDelay = GroundCannons.LastBoomDelay; }
            }
            lastQueued = q;
            // the flash is seen at once: on the frame the shell leaves, or (drawn before the shells fly) the next
            if (pendingFlash >= 0) { if (FlashesOn() == 0) unlit++; pendingFlash = -1; }
            if (launched > 0 && FlashesOn() == 0) pendingFlash = f;
            if (firstBoom < 0 && AltitudeSfx.Booms > booms0) firstBoom = f;
            rumble = Mathf.Max(rumble, AltitudeSfx.RumbleLevel);
        }
        float lag = (firstBoom - firstQueued) * Dt;
        Check("THE BOOM COMES LATE: the flash at once, the boom " + lag.ToString("0.000") + " s later (BoomDelay(far) " + firstDelay.ToString("0.000") + "; delays seen " + minDelay.ToString("0.00") + ".." + maxDelay.ToString("0.00") +
              ", within " + AltitudeTuning.BoomDelayMin + ".." + AltitudeTuning.BoomDelayMax + "); " + GroundCannons.BoomsPlayed + " booms played of " + (GroundCannons.BoomsQueued - queued0) + " queued, " + (AltitudeSfx.Booms - booms0) + " heard",
              firstQueued >= 0 && firstBoom > firstQueued && Mathf.Abs(lag - firstDelay) <= 2f * Dt + 1e-4f && minDelay >= AltitudeTuning.BoomDelayMin - 1e-4f && maxDelay <= AltitudeTuning.BoomDelayMax + 1e-4f &&
              AltitudeSfx.Booms - booms0 == GroundCannons.BoomsPlayed);
        Check("... every shell that leaves a muzzle is seen and heard: " + launches + " muzzle launches, " + (GroundCannons.BoomsQueued - queued0) + " booms queued, " + unlit + " launches with no flash on that frame or the next",
              launches > 0 && GroundCannons.BoomsQueued - queued0 == launches && unlit == 0);
        // PAUSE with booms on their way: they wait, and come when the world runs again
        for (int i = 0; i < 600 && GroundCannons.BoomsPending == 0; i++) Frame(wb);
        int pending = GroundCannons.BoomsPending, heard = AltitudeSfx.Booms, played = GroundCannons.BoomsPlayed, queued = GroundCannons.BoomsQueued;
        Time.timeScale = 0f;
        float pausedRumble = 0f;
        for (int i = 0; i < 240; i++) { Frame(wb); pausedRumble = Mathf.Max(pausedRumble, AltitudeSfx.RumbleLevel); }
        bool held = pending > 0 && GroundCannons.BoomsPending == pending && AltitudeSfx.Booms == heard && GroundCannons.BoomsPlayed == played && GroundCannons.BoomsQueued == queued;
        Time.timeScale = 1f;
        int after = 0;
        while (AltitudeSfx.Booms == heard && after < 60) { Frame(wb); after++; }
        Check("PAUSE holds the booms on their way: " + pending + " pending through 240 frames at dt 0 (" + GroundCannons.BoomsPending + " after, " + (AltitudeSfx.Booms - heard) + " heard), the rumble bed down (" + pausedRumble +
              ", " + rumble.ToString("0.00") + " under fire); resumed, the next boom comes " + (after * Dt).ToString("0.000") + " s later",
              held && pausedRumble == 0f && rumble > 0f && AltitudeSfx.Booms > heard && after * Dt <= AltitudeTuning.BoomDelayMax + 2f * Dt);
        Check("the live pool never fills: at most " + GroundCannons.MostInAir + " of " + GroundCannonTuning.MaxShells + " shells in the air at once", GroundCannons.MostInAir > 0 && GroundCannons.MostInAir < GroundCannonTuning.MaxShells);
        GroundCannons.AllowOverride = null;
    }

    // ------------------------------------------------------------------ THE REAL PLAY PATH --

    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic;

    // A real WorldManager on the scene, its level begun (SpeedCapTest.World): the clock AltitudeChange.Read reads.
    static WorldManager PlayWorld(string world)
    {
        BossEncounter.ResetRun();
        RunLoop.Reset();
        PortalPressure.Reset();
        SpeedRamp.ResetBoost();
        score.pauseCounter = 0;
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, WorldIndex(world));
        var wm = new GameObject("~WorldManager").AddComponent<WorldManager>();
        wm.SendMessage("Awake");
        typeof(WorldManager).GetField("distanceLeft", Inst).SetValue(wm, wm.WorldDistance);
        typeof(WorldManager).GetField("levelBegun", Inst).SetValue(wm, true);
        typeof(WorldManager).GetMethod("ApplyDifficulty", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { WorldManager.Current });
        return wm;
    }

    // The level `at` seconds in, the rest of the baseline (190) still to fly at the current speed (DevSetLevelClock's own
    // arithmetic, without its developer-mode gate): the level clock then runs one second a second.
    static void SetLevelClock(WorldManager wm, float at)
    {
        float rate = (float)typeof(WorldManager).GetField("appliedRate", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        typeof(WorldManager).GetField("levelSeconds", Inst).SetValue(wm, at);
        typeof(WorldManager).GetField("distanceLeft", Inst).SetValue(wm, SpeedRamp.DistanceOver(SpeedRamp.Natural, rate, SpeedRamp.Cap, WorldManager.BaselineWorldSeconds - at));
    }

    // One frame of play: the level clock (WorldManager.Update's Tick), then the backdrop (and with it AltitudeChange.Step).
    static void PlayFrame(WorldManager wm, WorldBackdrop wb)
    {
        if (WorldManager.Flying) wm.Tick(Dt);
        wb.Step(Dt);
    }

    static int ReportCount(string report, string key)
    {
        if (string.IsNullOrEmpty(report)) return -1;
        int i = report.IndexOf(key, System.StringComparison.Ordinal);
        if (i < 0) return -1;
        i += key.Length;
        int n = 0, digits = 0;
        while (i < report.Length && char.IsDigit(report[i])) { n = n * 10 + (report[i] - '0'); i++; digits++; }
        return digits > 0 ? n : -1;
    }

    static float Lum(Color c) { return .2126f * c.r + .7152f * c.g + .0722f * c.b; }
    static readonly string[] OutlineSides = { "OutlineUp", "OutlineDown", "OutlineLeft", "OutlineRight" };

    // The outline round a cannon's base: four copies of its sprite, each OutlineWidth (cannon-local) off it up, down, left and
    // right, enabled, coloured to CONTRAST with the base as drawn (ink darker on lit grounds, a rim brighter on the dark ones).
    static bool Outlined(Transform root, SpriteRenderer baseSr, CannonDef d)
    {
        float drawn = Lum(baseSr.color) * Luminance(d.BaseArt);
        int found = 0;
        foreach (string side in OutlineSides)
        {
            var t = root.Find(side);
            var sr = t != null ? t.GetComponent<SpriteRenderer>() : null;
            if (sr == null || !sr.enabled || sr.sprite != baseSr.sprite || sr.color.a < .4f) return false;
            if (Mathf.Abs(t.localPosition.magnitude - GroundCannonTuning.OutlineWidth) > 1e-4f) return false;
            float l = Lum(sr.color);
            if (GroundCannonTuning.RimLit(d.world) ? l < drawn + .2f : l > drawn - .05f) return false;
            found++;
        }
        return found == 4;
    }

    // The cannon's base against everything else drawn: above every renderer of the backdrop set that is not the cannons' own,
    // the shells' or the veil's (by sorting layer, then order); under the veil and the ship's ground shadow. And its own stack.
    static string DrawOrder(BackdropSet set, Transform root, SpriteRenderer baseSr, out bool ordered, out bool stacked)
    {
        int mine = SortingLayer.GetLayerValueFromID(baseSr.sortingLayerID), order = baseSr.sortingOrder;
        var shells = set.Root.Find("AltitudeShells");
        var veil = AltitudeChange.Veil != null ? AltitudeChange.Veil.Root : null;
        int over = 0, looked = 0, topOther = int.MinValue;
        string offenders = "";
        foreach (var r in set.Root.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            var t = r.transform;
            if ((GroundCannons.Holder != null && t.IsChildOf(GroundCannons.Holder)) || (shells != null && t.IsChildOf(shells)) || (veil != null && t.IsChildOf(veil))) continue;
            looked++;
            int layer = SortingLayer.GetLayerValueFromID(r.sortingLayerID);
            if (layer == mine) topOther = Mathf.Max(topOther, r.sortingOrder);
            if (layer > mine || (layer == mine && r.sortingOrder >= order)) { over++; if (over <= 4) offenders += " " + r.name + " (" + r.sortingOrder + ")"; }
        }
        int veilLow = int.MaxValue, shadowLow = int.MaxValue;
        if (veil != null) foreach (var r in veil.GetComponentsInChildren<Renderer>(true)) veilLow = Mathf.Min(veilLow, r.sortingOrder);
        var shadow = AltitudeShipFx.ShadowRoot;
        if (shadow != null) foreach (var r in shadow.GetComponentsInChildren<Renderer>(true)) shadowLow = Mathf.Min(shadowLow, r.sortingOrder);
        ordered = looked > 0 && over == 0 && order < AltitudeVeil.Order && order < veilLow && shadow != null && order < shadowLow;
        int o = GroundCannonTuning.Order;
        System.Func<string, int> at = path => { var c = root.Find(path); var sr = c != null ? c.GetComponent<SpriteRenderer>() : null; return sr != null ? sr.sortingOrder : int.MinValue; };
        stacked = at("Pad") == o && at("Shadow") == o + 1 && order == o + 3 && at("Turret") == o + 5 && at("Turret/Flash") == o + 6 && at("Turret/Beacon") == o + 7;
        foreach (string side in OutlineSides) if (at(side) != o + 2 || at("Turret/" + side) != o + 4) stacked = false;
        return "base at " + order + ", over all " + looked + " other drawn renderers of the set (the highest " + topOther + ")" + (over > 0 ? "; UNDER " + over + ":" + offenders : "") + "; under the veil (" +
               (veil != null ? veilLow.ToString() : "none built; its Order " + AltitudeVeil.Order) + ") and the ship's shadow (" + (shadow != null ? shadowLow.ToString() : "none") + ")";
    }

    static void RealPlayPath()
    {
        var savedInput = AltitudeChange.InputOverride;
        int savedWorld = PlayerPrefs.GetInt(WorldManager.PrefsCurrentWorld, 0), savedDev = PlayerPrefs.GetInt(DeveloperUnlocks.EnabledKey, 0), savedRush = PlayerPrefs.GetInt(DescentDev.RushKey, 0);
        try
        {
            AltitudeChange.InputOverride = null;      // the game's own situation: AltitudeChange.Read
            AltitudeChange.PlayOverride = true;       // ... as in play (WorldManager's clock, the art gate)
            AltitudeSpeed.Enabled = true;             // ... and the pass flying slow, as in play
            GroundCannons.ShipOverride = null; GroundCannons.LaneOverride = null; GroundCannons.LoopOverride = null; GroundCannons.AllowOverride = null;
            PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
            foreach (string w in Planets) PlayPass(w, w == Planets[0]);   // (the first also flies to the pass's end, for its log line)
            PlayDescentRush("Ember");
        }
        finally
        {
            AltitudeChange.InputOverride = savedInput;
            AltitudeChange.PlayOverride = false;
            AltitudeSpeed.Enabled = false;
            AltitudeShipFx.ShipOverride = null;
            DescentDev.SetRushMode(savedRush);
            PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, savedDev);
            PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, savedWorld);
            BossEncounter.ResetRun();
            SpeedRamp.ResetBoost();
            AltitudeChange.Reset();
        }
    }

    static void PlayPass(string world, bool toTheEnd)
    {
        AltitudeShipFx.ShipOverride = null;
        var wb = Fresh(world, 1);
        var set = wb.Current;
        var wm = PlayWorld(world);
        SpriteRenderer hull; Sprite a, b;
        AltitudeShipFx.ShipOverride = FakeShip(out hull, out a, out b);   // (a hull for the ship's ground shadow)
        GroundCannons.ResetCounters();
        AltitudeSfx.ResetCounters();
        var plan = AltitudeTuning.For(world);
        float start = plan.diveAt - AltitudeTuning.WarnSeconds - .3f;
        SetLevelClock(wm, start);
        var read = AltitudeChange.Read(world);
        bool clockOk = read.live && Mathf.Abs(read.levelClock - start) < .05f && Mathf.Abs(read.secondsLeft - (WorldManager.BaselineWorldSeconds - start)) < .5f && !read.forceClimb && !read.blocked;
        var cam = Camera.main;
        float halfW = cam.orthographicSize * cam.aspect, halfH = cam.orthographicSize;
        float pxPerUnit = 1080f / (2f * halfW);   // (Fresh: a 1080 x 2400 phone)
        float size = GroundCannonTuning.SizeFor(world);
        int lowFrames = 0, minActive = 99, minInView = 99, badBase = 0, badOutline = 0, badSize = 0, beaconOn = 0, beaconOff = 0, looks = 0;
        float narrowestPx = 999f, floorPx = 0f, hostileFor = 0f, k = 1f;
        string order = null; bool ordered = false, stacked = false;
        int maxFrames = (int)((1f + AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 6f) / Dt);
        for (int f = 0; f < maxFrames && hostileFor < 4.5f; f++)
        {
            PlayFrame(wm, wb);
            if (!AltitudeChange.Hostile) continue;
            hostileFor += Dt;
            if (hostileFor < GroundCannons.FadeInSeconds + .2f) continue;   // (seeded in the dive, they fade in under the veil)
            lowFrames++;
            minActive = Mathf.Min(minActive, GroundCannons.ActiveCannons);
            k = set.GroundScale;
            floorPx = size * k * pxPerUnit * .98f;
            int inView = 0;
            for (int i = 0; i < GroundCannonTuning.Pool; i++)
            {
                float x, rx, ry; double gy; Transform root; CannonDef d;
                if (!GroundCannons.CannonAt(i, out x, out gy, out rx, out ry, out root, out d)) continue;
                Vector3 p = root.position - cam.transform.position;
                if (Mathf.Abs(p.x) > halfW || Mathf.Abs(p.y) > halfH) continue;   // (the next one is seeded just above the view)
                inView++; looks++;
                var sr = root.GetComponent<SpriteRenderer>();
                if (sr == null || !root.gameObject.activeInHierarchy || !sr.enabled || sr.sprite == null || sr.color.a <= .9f) { badBase++; continue; }
                if (!Outlined(root, sr, d)) badOutline++;
                var bt = root.Find("Turret/Beacon");
                var beacon = bt != null ? bt.GetComponent<SpriteRenderer>() : null;
                if (beacon == null) badOutline++;
                else if (bt.localPosition == Vector3.zero) { if (beacon.enabled) beaconOn++; else beaconOff++; }   // (at the muzzle tip it is the glint)
                float px = root.lossyScale.x * pxPerUnit;
                narrowestPx = Mathf.Min(narrowestPx, px);
                if (px < floorPx || Mathf.Abs(root.lossyScale.x - k * size) > .01f) badSize++;
                if (order == null && hostileFor > 2f) order = DrawOrder(set, root, sr, out ordered, out stacked);
            }
            minInView = Mathf.Min(minInView, inView);
        }
        string report = GroundCannons.PassReport();
        string tag = world + ", THE REAL PLAY PATH";
        Check(tag + ": a real WorldManager's level clock (" + read.levelClock.ToString("0.0") + " s in, " + read.secondsLeft.ToString("0.0") + " s to the boss), read by AltitudeChange.Read with no input override, brings the pass: hostile for " +
              hostileFor.ToString("0.0") + " s", clockOk && hostileFor >= 4.5f - 1e-3f);
        Check(tag + ": THE CANNONS ARE THERE -- " + minActive + " on the ground at the fewest (2 or more), " + minInView + " in view at the fewest (MostInView " + GroundCannons.MostInView + "), " + GroundCannons.Placed + " placed",
              lowFrames > 0 && minActive >= 2 && minInView >= 1 && GroundCannons.MostInView >= 1);
        Check(tag + ": ... each one in view is drawn: base enabled, its sprite set, faded in (alpha > 0.9) -- " + badBase + " bad of " + looks + " looks", looks > 0 && badBase == 0);
        Check(tag + ": ... " + (order ?? "never looked at"), order != null && ordered);
        Check(tag + ": ... in its own stack: pad, contact shadow, 4 outline copies, base, 4 turret outline copies, turret, flash, beacon (Order " + GroundCannonTuning.Order + " +0..+7)", order != null && stacked);
        Check(tag + ": ... outlined by its four copies " + GroundCannonTuning.OutlineWidth + " off it, " + (GroundCannonTuning.RimLit(world) ? "a rim of light brighter" : "ink darker") + " than the base as drawn (" + badOutline + " bad), its beacon blinking (" + beaconOn + " frames on, " + beaconOff + " off)", looks > 0 && badOutline == 0 && beaconOn > 0 && beaconOff > 0);
        Check(tag + ": ... at its world's own size (SizeFor " + size.ToString("0.000") + " x the ground's x" + k.ToString("0.00") + "): " + narrowestPx.ToString("0") + " px wide at the narrowest on a 1080-wide phone (floor " +
              floorPx.ToString("0") + " px; " + badSize + " off)", looks > 0 && badSize == 0 && narrowestPx >= floorPx && Mathf.Approximately(size, GroundCannonTuning.BasePixels(world) * GroundCannonTuning.PixelUnits));
        Check(tag + ": ... and firing: " + GroundCannons.ShellsFired + " shells in " + GroundCannons.Spells + " spells (most in the air " + GroundCannons.MostInAir + " of " + GroundCannonTuning.MaxShells + "); the pass report: '" + report + "'",
              GroundCannons.ShellsFired > 0 && ReportCount(report, "cannons placed ") > 0 && GroundCannons.MostInAir < GroundCannonTuning.MaxShells);
        if (toTheEnd && !AltitudeTuning.LowBoss(world))
        {
            // the end of the pass: the log line every development build writes
            SetLevelClock(wm, plan.climbAt - AltitudeTuning.WindDownSeconds - .2f);
            int most = (int)((AltitudeTuning.WindDownSeconds + AltitudeTuning.ClimbSeconds + 1f) / Dt);
            for (int f = 0; f < most && AltitudeChange.Phase != AltitudePhase.Done; f++) PlayFrame(wm, wb);
            string last = AltitudeChange.LastPassReport;
            Check(tag + ": as the pass ends its log line is written: '" + last + "'", AltitudeChange.Phase == AltitudePhase.Done && last != null &&
                  last.StartsWith("[Altitude] low pass over on " + world + ": cannons placed ") && ReportCount(last, "cannons placed ") > 0);
        }
        AltitudeShipFx.ShipOverride = null;
    }

    // DESCENT RUSH once, all the way through the game's own code: DescentDev jumps the level with WorldManager.DevSetLevelClock.
    static void PlayDescentRush(string world)
    {
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        DescentDev.SetRushMode(DescentDev.RushOn);
        if (!DeveloperUnlocks.Enabled) { Check("DESCENT RUSH, the real path: not in this build (no developer mode) -- nothing to fly", true); return; }
        var wb = Fresh(world, 1);
        var wm = PlayWorld(world);
        GroundCannons.ResetCounters();
        DescentDev.Reset(); DescentDev.ResetCounters();
        SetLevelClock(wm, 5f);
        float target = DescentDev.TargetClock(world), jumpedTo = -1f, hostileFor = 0f;
        int most = (int)((BossConfig.DevRushAfterSeconds + DescentDev.LeadSeconds + AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 14f) / Dt);
        // (4 s of the pass, and on until the first shell: which cannon is in view first rides on the shared cannon rng -- up to 12 s)
        for (int f = 0; f < most && (hostileFor < 4f || (GroundCannons.ShellsFired == 0 && hostileFor < 12f)); f++)
        {
            PlayFrame(wm, wb);
            if (jumpedTo < 0f && DescentDev.Skips > 0) jumpedTo = wm.LevelClockSeconds;
            if (AltitudeChange.Hostile) hostileFor += Dt;
        }
        Check("DESCENT RUSH, the real path (" + world + ", no SkipOverride, no input override): WorldManager.DevSetLevelClock jumps the level from 5 s to " + jumpedTo.ToString("0.0") + " s (its target " + target.ToString("0.0") +
              "), the pass comes and the cannons fire (" + GroundCannons.ActiveCannons + " on the ground, " + GroundCannons.ShellsFired + " shells, " + DescentDev.Skips + " jump)",
              DescentDev.Skips == 1 && Mathf.Abs(jumpedTo - target) < .1f && hostileFor >= 4f - 1e-3f && GroundCannons.ActiveCannons >= 2 && GroundCannons.ShellsFired > 0);
    }

    // ------------------------------------------------------------------ score --

    static void ScoreBonus()
    {
        RunScore.EndRun(RunScore.RunId);
        float k = 1f;
        RunScore.LowBonusSource = () => k;
        RunScore.BeginRun(true, false);
        int dust = RunScore.OnDust(DustSize.Large), atom = RunScore.OnAtom(RunScore.Atom.Heal), elite = RunScore.OnElite(Vector3.zero, 100, false);
        int world = RunScore.OnWorldCleared(1);
        k = AltitudeTuning.LowScoreMultiplier;
        Check("the bonus is read from the pass (" + RunScore.LowBonus + ")", Mathf.Approximately(RunScore.LowBonus, 1.5f));
        int dustLow = RunScore.OnDust(DustSize.Large), atomLow = RunScore.OnAtom(RunScore.Atom.Heal), eliteLow = RunScore.OnElite(Vector3.zero, 100, false);
        int worldLow = RunScore.OnWorldCleared(1);
        Check("down low: star dust " + dust + " -> " + dustLow + ", an atom " + atom + " -> " + atomLow + ", an elite " + elite + " -> " + eliteLow + " (x1.5, rounded)",
              dustLow == Mathf.RoundToInt(dust * 1.5f) && atomLow == Mathf.RoundToInt(atom * 1.5f) && eliteLow == Mathf.RoundToInt(elite * 1.5f) && eliteLow == 150);
        Check("the world bonus is not scaled (" + world + " -> " + worldLow + ")", world > 0 && worldLow >= world && worldLow < world * 1.2f);
        // (no x2 streak in either minute -- .6 is past the cap, and a x2 would ADD to the pass's x1.5: StreakAdds)
        long before = RunScore.Total;
        for (int i = 0; i < 60; i++) { ScoreMultiplier.OnHeartLost(); RunScore.Tick(1f, .6f); }
        long lowMinute = RunScore.Total - before;
        k = 1f; before = RunScore.Total;
        for (int i = 0; i < 60; i++) { ScoreMultiplier.OnHeartLost(); RunScore.Tick(1f, .6f); }
        long cruiseMinute = RunScore.Total - before;
        Check("distance: a minute down low pays ~x1.5 a minute at cruise (" + cruiseMinute + " -> " + lowMinute + ")", lowMinute >= cruiseMinute && lowMinute <= cruiseMinute * 1.5f + 2);
        Check("what the bonus added is kept apart (" + RunScore.LowBonusPoints + ") and is inside the total", RunScore.LowBonusPoints > 0 && RunScore.LowBonusPoints < RunScore.Total);
        var parts = RunScore.Parts;
        Check("the death panel's rows still add up to the total", parts.Total == RunScore.Total);
        StreakAdds(() => k, v => k = v, dust);
        parts = RunScore.Parts;
        Check("... and still do with the x2 streak and the pass added together", parts.Total == RunScore.Total);
        RunScore.EndRun(RunScore.RunId);
        k = 1.5f;
        Check("no run, no bonus", RunScore.LowBonus == 1f);
        RunScore.LowBonusSource = null;
        Check("with no pass the game's own source reads 1", RunScore.LowBonus == 1f && AltitudeChange.ScoreBonus == 1f);
        Check("the HUD plate reads 'x1.5 LOW', 'x3.5 LOW' with a x2 carried in (and nothing at x1)",
              ScoreHud.LowTagLabel(AltitudeTuning.LowScoreMultiplier) == "x1.5 LOW" && ScoreHud.LowTagLabel(ScoreMultiplier.FactorFor(true, AltitudeTuning.LowScoreMultiplier)) == "x3.5 LOW" &&
              ScoreHud.LowTagLabel(1f) == "" && AltitudeTuning.LowScoreTag.EndsWith("1.5 LOW"));
        Check("the leaderboard's rules are untouched by the bonus (it is a factor inside RunScore, no new board field)",
              !File.ReadAllText("Assets/Scripts/Core/Leaderboards/Shared/SharedBoardLimits.cs").Contains("LowBonus"));
    }

    // x2 + x1.5 = x3.5 (user, 2026-11-30: "make 2+1.5 = 3.5x"): a x2 streak carried into the pass and the pass's bonus ADD,
    // as one factor (they used to multiply to x3). Star dust is the yardstick: it has no chain. `dust`: a large dust at x1.
    static void StreakAdds(System.Func<float> get, System.Action<float> set, int dust)
    {
        Check("the factors add: x2 + x1.5 = x3.5, x1.5 alone, x2 outside the pass, x1 with neither",
              Mathf.Approximately(ScoreMultiplier.FactorFor(true, 1.5f), 3.5f) && Mathf.Approximately(ScoreMultiplier.FactorFor(false, 1.5f), 1.5f) &&
              Mathf.Approximately(ScoreMultiplier.FactorFor(true, 1f), 2f) && Mathf.Approximately(ScoreMultiplier.FactorFor(false, 1f), 1f));
        float was = get();
        try
        {
            set(1f);
            ScoreMultiplier.Tick(ScoreMultiplier.StreakSeconds + 1f, SpeedRamp.Cap);
            bool on = ScoreMultiplier.Active;
            int cruise2 = RunScore.OnDust(DustSize.Large);
            set(AltitudeTuning.LowScoreMultiplier);
            long share = RunScore.LowBonusPoints;
            int low35 = RunScore.OnDust(DustSize.Large);
            share = RunScore.LowBonusPoints - share;
            Check("x2 carried into the pass: a large dust pays " + dust + " plain, " + cruise2 + " at x2, " + low35 + " down low (x3.5 = " +
                  Mathf.RoundToInt(dust * 3.5f) + ", not x3); the pass's share " + share + " = " + (low35 - cruise2),
                  on && cruise2 == dust * 2 && low35 == Mathf.RoundToInt(dust * 3.5f) && share == low35 - cruise2);
            Check("... the plate's factor reads 3.5", Mathf.Approximately(ScoreHud.LowTagFactor(), 3.5f));
            ScoreMultiplier.OnHeartLost();
            int lost = RunScore.OnDust(DustSize.Large);
            Check("a heart lost down low ends the x2: " + lost + " (x1.5 = " + Mathf.RoundToInt(dust * 1.5f) + "), the plate drops to 1.5",
                  !ScoreMultiplier.Active && lost == Mathf.RoundToInt(dust * 1.5f) && Mathf.Approximately(ScoreHud.LowTagFactor(), 1.5f));
            // the streak cannot build down low (RunScore.Tick skips it while the pass holds the ship); a x2 kept to the climb pays x2 again after it
            ScoreMultiplier.Tick(ScoreMultiplier.StreakSeconds + 1f, SpeedRamp.Cap);
            int again = RunScore.OnDust(DustSize.Large);
            set(1f);
            int after = RunScore.OnDust(DustSize.Large);
            Check("a x2 still held after the climb pays x2 again (" + again + " down low -> " + after + " after), the plate gone (factor " + ScoreHud.LowTagFactor() + ")",
                  ScoreMultiplier.Active && again == Mathf.RoundToInt(dust * 3.5f) && after == dust * 2 && ScoreHud.LowTagFactor() == 1f);
        }
        finally { ScoreMultiplier.OnHeartLost(); set(was); }
    }

    // ------------------------------------------------------------------ the star dust shower --

    static void DustShower()
    {
        // a planet's star dust (AltitudeChangeTest's model): the level's seconds (190) at x1 and a boss fight of about 40 s at the boss's x3;
        // the shower adds (rate - 1) x the seconds it runs. Those seconds are flown here on the real pass (AltitudePass, the
        // level clock and the boss's arrival as the game gives them) under AltitudeChange.DustRate's own rule: rewards on, Low.
        float planetDust = WorldManager.BaselineWorldSeconds + 40f * PickupRules.BossStarDustMultiplier;
        Check("the shower is a light one: x" + AltitudeTuning.LowDustRate + " (under the boss's x" + PickupRules.BossStarDustMultiplier + ")",
              AltitudeTuning.LowDustRate > 1.3f && AltitudeTuning.LowDustRate <= 1.8f && AltitudeTuning.LowDustRate < PickupRules.BossStarDustMultiplier);
        foreach (string w in Planets)
        {
            bool lowBoss = AltitudeTuning.LowBoss(w);
            var pass = new AltitudePass();
            pass.Begin(w);
            float level = 0f, shower = 0f, run = 0f;
            for (float t = 0f; t < WorldManager.BaselineWorldSeconds + 40f; t += Dt)   // (the level, then 40 s of the boss: a low boss world's fight is down low)
            {
                float left = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - level);
                float lead = lowBoss && pass.Phase != AltitudePhase.Cruise && pass.Phase != AltitudePhase.Done ? AltitudeTuning.LowBossWarnSeconds : AltitudeTuning.BossWarnSeconds;
                bool near = left <= lead, running = level >= WorldManager.BaselineWorldSeconds;
                pass.Step(Dt, new AltitudeInput { live = true, levelClock = Mathf.Min(level, WorldManager.BaselineWorldSeconds), secondsLeft = left, bossNear = near, bossRunning = running, forceClimb = near && !lowBoss });
                if (pass.Rewarding && pass.Phase == AltitudePhase.Low) shower += Dt;
                // (the gravity run, 1.3.0: GravityRun.Active's window -- the pull, then down low to the boss approach -- at x3)
                if (pass.Phase == AltitudePhase.Dive || (pass.Phase == AltitudePhase.Low && pass.ReachedLow && !pass.WindDown && !pass.Beat && !pass.Locked && !pass.PassOver)) run += Dt;
                level += Dt;
            }
            // the 1.3.0 gravity run lifts the shower to x3 for its window (user-set); the light x1.71 remains for the rest
            float runExtra = (GravityRunTuning.DustMultiplier - 1f) * run / planetDust;
            Check(w + ": the gravity run's x" + GravityRunTuning.DustMultiplier + " dust runs " + run.ToString("0.0") + " s and adds +" + (100f * runExtra).ToString("0.0") +
                  "% to the planet's star dust (it is the rush: under the boss fight's own share, " + (100f * 40f * PickupRules.BossStarDustMultiplier / planetDust).ToString("0") + "%)",
                  run > AltitudeTuning.DiveSeconds && runExtra < 40f * PickupRules.BossStarDustMultiplier / planetDust);
            shower = Mathf.Max(0f, shower - Mathf.Max(0f, run - AltitudeTuning.DiveSeconds));
            float extra = (AltitudeTuning.LowDustRate - 1f) * shower / planetDust;
            if (lowBoss)
                Check(w + " (low boss): the shower runs " + shower.ToString("0.0") + " s (the pass, then its " + AltitudeTuning.LowBossWarnSeconds + " s warning down low) and adds +" + (100f * extra).ToString("0.0") +
                      "% to the planet's star dust (under 20%)", extra < .2f);
            else
                Check(w + ": the shower runs " + shower.ToString("0.0") + " s (the minute of threat and the wind-down) and adds +" + (100f * extra).ToString("0.0") + "% to the planet's star dust (at most 15%)",
                      extra <= .15f);
        }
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
        StepLive(wb, AltitudeTuning.WarnSeconds + .2f);
        bool grabFirst = AltitudeChange.Phase == AltitudePhase.Dive && AltitudeShipFx.Grabbing && AltitudeShipFx.Rolling == AltitudeShipFx.Roll.None && AltitudeShipFx.Rolls == 0;
        StepLive(wb, AltitudeShipFx.GrabSeconds);
        bool divingRoll = grabFirst && AltitudeChange.Phase == AltitudePhase.Dive && AltitudeShipFx.Rolling == AltitudeShipFx.Roll.Full && AltitudeShipFx.Rolls == 1;
        Time.timeScale = 0f;
        float deg = AltitudeShipFx.RollDegrees;
        StepLive(wb, 2f);
        bool liveHeld = AltitudeShipFx.RollDegrees == deg && AltitudeShipFx.RollShield && AltitudeChange.Phase == AltitudePhase.Dive;
        Time.timeScale = 1f;
        float pitchTop = 0f, flareTop = 0f; bool standInDive = true, pitchAfterRoll = false;
        StepLive(wb, AltitudeTuning.DiveSeconds + 1f, () =>
        {
            if (AltitudeChange.Phase != AltitudePhase.Dive) return;
            pitchTop = Mathf.Max(pitchTop, AltitudeShipFx.Pitch);
            flareTop = Mathf.Max(flareTop, AltitudeShipFx.EngineFlare);
            float p = AltitudeChange.Pass.MoveProgress;
            if (p > .1f && p < .9f && (AltitudeShipFx.StandIn == null || !AltitudeShipFx.StandIn.enabled || hull.enabled)) standInDive = false;
            if (AltitudeShipFx.Rolling == AltitudeShipFx.Roll.None && AltitudeShipFx.StandIn != null && AltitudeShipFx.StandIn.transform.localScale.y < AltitudeShipFx.StandIn.transform.localScale.x - .01f) pitchAfterRoll = true;
        });
        bool twoInDive = AltitudeShipFx.Rolls == 2 && AltitudeShipFx.DiveRolls == 2;
        bool pitchRests = AltitudeShipFx.Pitch == 0f && AltitudeShipFx.EngineFlare == 1f && AltitudeShipFx.StandIn == null && hull.enabled;
        Check("live: the hull noses down through the dive (drawn up to " + pitchTop.ToString("0.00") + " shorter, after the roll too) and its engines flare (x" + flareTop.ToString("0.00") +
              "), drawn by the stand-in; level and back on its own sprite down low",
              pitchTop > AltitudeShipFx.DivePitch * .9f && flareTop > 1f + AltitudeShipFx.DiveFlare * .9f && standInDive && pitchAfterRoll && pitchRests);
        clock = plan.climbAt;
        StepLive(wb, .3f);
        bool climbRoll = AltitudeChange.Phase == AltitudePhase.Climb && AltitudeShipFx.Rolling == AltitudeShipFx.Roll.Full && AltitudeShipFx.Rolls == 3;
        StepLive(wb, AltitudeTuning.ClimbSeconds + .5f);
        Check("live: the dive grabs the ship first, then rolls it twice (as the grab lets go, and past the punch), the climb once (" + AltitudeShipFx.Rolls + " rolls), safe every time",
              divingRoll && twoInDive && climbRoll && AltitudeShipFx.Rolls == 3);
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
        RunScore.BeginRun(true, false);
        Random.InitState(977);
        var director = new GameObject("~EliteDirector").AddComponent<EliteDirector>();
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        int escapes = EliteShip.Escapes, quiet = EliteShip.QuietExits;
        long scoreBefore = RunScore.Total;

        var castTimes = new List<float>();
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
            // the walker: the pilot walks to the cannons' safe lane at the budget's speed (and does nothing about the elites)
            Vector3 p = pilot.position;
            if (volley.Threat) p.x = Mathf.MoveTowards(p.x, volley.SafeX(p, PilotPad), PilotSpeed * Dt);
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
                    // its shadow: two elites can be off the board at once, and which of them a shadow belongs to cannot be told
                    // from outside, so each way in takes the OLDEST shadow not yet used: every way in has its own shadow,
                    // cast at least a beat before, exactly when none is missing and the oldest one left is a beat old
                    if (castTimes.Count == 0 || EntryShadows.Clock - castTimes[0] < beat - 2.5f * Dt) shadowLate++;
                    if (castTimes.Count > 0) castTimes.RemoveAt(0);
                }
                offBoard[e] = off;
            }
            // each new shadow belongs to a ship that is waiting off the board without one
            while (lastCasts < EliteDogfight.Entries)
            {
                lastCasts++;
                castTimes.Add(EntryShadows.Clock);
            }
            peak = Mathf.Max(peak, alive);
            if (GroundCannons.Charges > lastCharges && lastEliteThreat) chargeInAttack++;
            lastCharges = GroundCannons.Charges;
            lastEliteThreat = EliteDogfight.EliteThreat;
            if (volley.Threat && anyAttack) overlapFrames++;
        };
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + .3f, each);
        Check(world + ": the pass turns hostile on reaching low altitude", AltitudeChange.Hostile && AltitudeChange.SuspendsSpawning);
        // the minute of threat (the default lane flies its first 30 s, then the clock jumps to the wind-down)
        float hostileFor = plan.climbAt - AltitudeTuning.WindDownSeconds - clock - .1f;
        if (!TestHarness.FullLane) hostileFor = Mathf.Min(hostileFor, 30f);
        StepLive(wb, hostileFor, each);
        clock = Mathf.Max(clock, plan.climbAt - AltitudeTuning.WindDownSeconds - .1f);
        var liveNow = EliteShip.Live;
        for (int i = 0; i < liveNow.Count; i++) if (liveNow[i] != null) breaks += liveNow[i].DogfightBreaks;
        int entered = EliteDogfight.Entered;
        Check(world + ": only the dogfight's elites are in the air (" + nonDogfight + " others), at most " + EliteDogfight.MaxOnScreen + " at once (" + peak + "), at most " + EliteDogfight.MaxPerPass + " a pass (" + entered + ", plus the gravity run's drip: " + EliteDogfight.Drips + ")",
              nonDogfight == 0 && peak >= 1 && peak <= EliteDogfight.MaxOnScreen && entered >= 2 && entered <= EliteDogfight.MaxPerPass + EliteDogfight.Drips);
        Check(world + ": dogfight style -- they come in " + entriesSeen + " times over the pass (first entries and re-engagements: " + EliteDogfight.Entries + " shadows cast), attack " + attacks + " times",
              entriesSeen >= 2 && EliteDogfight.Entries >= entriesSeen && attacks >= 1);   // (1.3.0, the gravity run: down low they hold the board -- no break-off re-entries)
        Check(world + ": SHADOWS AS WARNINGS -- every way in was shadowed on the ground a beat (" + beat.ToString("0.00") + " s) before the elite was on the board (" + shadowLate + " late or missing of " + entriesSeen + ")",
              shadowLate == 0 && Mathf.Approximately(beat, AltitudeTuning.ShadowLeadBeats * AltitudeTuning.FallbackBeatSeconds));
        Check(world + ": COMBINED FAIRNESS -- no elite attack ever started during a spell of cannon fire (a glint, a spell under way or a shell in the air: " + attackInVolley + "), no cannon ever began its glint with an elite attacking or its fire live (" +
              chargeInAttack + "), and the two were never committed in the same frame (" + overlapFrames + " of " + frames + ")", attackInVolley == 0 && chargeInAttack == 0 && overlapFrames == 0 && EliteDogfight.Overlaps == 0);
        Check(world + ": ... while the cannons kept firing (" + GroundCannons.Volleys + " salvos in " + GroundCannons.Spells + " spells, " + GroundCannons.ShellsFired + " shells, most in the air " + GroundCannons.MostInAir + " of " +
              GroundCannonTuning.MaxShells + ") and the lane walker was never hit by one (" + cannonHits + ")",
              GroundCannons.Volleys >= 2 && GroundCannons.Spells >= 2 && cannonHits == 0 && GroundCannons.MostInAir < GroundCannonTuning.MaxShells);
        // the wind-down: they break off for good, quietly
        StepLive(wb, AltitudeTuning.WindDownSeconds + .2f, each);
        bool calm = !AltitudeChange.Hostile;
        int chargesAtCalm = GroundCannons.Charges;
        StepLive(wb, AltitudeTuning.ClimbSeconds + 1.5f, each);
        Check(world + ": at the wind-down the elites leave (" + EliteDogfight.Alive + " left) without a penalty (" + (EliteShip.QuietExits - quiet) + " quiet exits, " + (EliteShip.Escapes - escapes) +
              " escapes charged, score " + scoreBefore + " -> " + RunScore.Total + ")", calm && EliteDogfight.Alive == 0 && EliteShip.Escapes == escapes && EliteShip.QuietExits > quiet && RunScore.Total >= scoreBefore);
        Check(world + ": ... and the cannons hold their fire (no glint after 'ASCENDING'), their last shells done", GroundCannons.Charges == chargesAtCalm && !GroundCannons.Volley.Threat);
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
        Check("the tally banner: '" + AltitudeChange.TallyLine(2340, 85) + "'", AltitudeChange.TallyLine(2340, 85) == "LOW PASS\n+2,340  85 DUST");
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
