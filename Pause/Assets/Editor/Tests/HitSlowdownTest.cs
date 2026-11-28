using UnityEngine;

// A hit slows the ship (HitSlowdown): 5 HUD a hit, stacking down to a floor of 5, eased in, the ramp resuming from the
// reduced speed; not in the tutorial, not on a boss-held speed. ("...they can keep losing speed until they reach 5.")
public static class HitSlowdownTest
{
    static int fails;
    static void Check(string what, bool ok) { Debug.Log((ok ? "[HITSLOW] PASS  " : "[HITSLOW] FAIL  ") + what); if (!ok) fails++; }
    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    static int frame;

    static int Hud() { return Mathf.RoundToInt(moveBackGround.speed * 100f); }

    // Frames of flight at the ramp rate (the ease runs inside SpeedRamp.Tick).
    static void Fly(float seconds, float rate)
    {
        for (int i = 0, n = Mathf.RoundToInt(seconds / Dt); i < n; i++) { frame++; SpeedRamp.Tick(rate, SpeedRamp.Cap); }
    }

    static void Begin(int speedHud)
    {
        BossEncounter.ResetRun();
        SpeedRamp.ResetBoost();
        HitSlowdown.BeginRun();
        startMenu.youAreInTutorial = false;
        moveBackGround.speed = speedHud / 100f;
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        SpeedRamp.FrameOverride = () => frame;
        SpeedRamp.DeltaOverride = () => Dt;
        try
        {
            Constants();
            OneHit();
            Stacking();
            AtOrBelowFloor();
            Eased();
            RampResumes();
            NoHitNoChange();
            Tutorial();
            Wiring();
        }
        finally
        {
            SpeedRamp.FrameOverride = null;
            SpeedRamp.DeltaOverride = null;
            SpeedRamp.ResetFrameGuard();
            SpeedRamp.ResetBoost();
            BossEncounter.ResetRun();
            HitSlowdown.BeginRun();
            startMenu.youAreInTutorial = false;
            moveBackGround.speed = 0f;
        }
        Debug.Log("[HITSLOW] failures: " + fails);
        return fails;
    }

    static void Constants()
    {
        Check("5 HUD a hit, floor 5, eased over .3 to .5 s",
              HitSlowdown.HitLossHud == 5 && HitSlowdown.FloorHud == 5 && HitSlowdown.EaseSeconds >= .3f && HitSlowdown.EaseSeconds <= .5f);
        Check("pure: 30 -> 25, 8 -> 5, 5 and 3 unchanged",
              Mathf.Approximately(HitSlowdown.After(.30f), .25f) && Mathf.Approximately(HitSlowdown.After(.08f), .05f) &&
              Mathf.Approximately(HitSlowdown.After(.05f), .05f) && Mathf.Approximately(HitSlowdown.After(.03f), .03f));
    }

    static void OneHit()
    {
        Begin(30);
        HitSlowdown.OnHit();
        Fly(1f, 0f);
        Check("one hit at SPEED 30 -> 25", Hud() == 25);
    }

    static void Stacking()
    {
        Begin(30);
        string log = "";
        bool ok = true;
        int[] expect = { 25, 20, 15, 10, 5, 5, 5 };
        for (int i = 0; i < expect.Length; i++)
        {
            HitSlowdown.OnHit();
            Fly(1f, 0f);
            log += Hud() + " ";
            ok &= Hud() == expect[i];
        }
        Check("hit after hit: " + log + "(30 down to the floor of 5, never under)", ok);
        Begin(33);
        for (int i = 0; i < 20; i++) HitSlowdown.OnHit();
        Fly(3f, 0f);   // (a 28 HUD drop eases at 5 per .4 s: 2.24 s)
        Check("hits stacked inside one ease still floor at 5 (33 -> 5)", Hud() == 5);
    }

    static void AtOrBelowFloor()
    {
        Begin(5);
        HitSlowdown.OnHit(); Fly(1f, 0f);
        Check("at SPEED 5 a hit changes nothing", Hud() == 5 && !HitSlowdown.Easing);
        Begin(3);
        HitSlowdown.OnHit(); Fly(1f, 0f);
        Check("under 5 (3) a hit changes nothing, and does not raise it", Hud() == 3);
    }

    static void Eased()
    {
        Begin(30);
        HitSlowdown.OnHit();
        Fly(HitSlowdown.EaseSeconds * .5f, 0f);
        int mid = Hud();
        Check("the drop is eased, not snapped: halfway through it reads between 25 and 30 (" + mid + ")", mid > 25 && mid < 30);
        Fly(HitSlowdown.EaseSeconds, 0f);
        Check("and lands on 25", Hud() == 25 && !HitSlowdown.Easing);
    }

    static void RampResumes()
    {
        Begin(30);
        HitSlowdown.OnHit();
        Fly(1f, .02f);
        float v = moveBackGround.speed;
        Check("after a hit the ramp climbs from the reduced speed (not the start speed): " + v.ToString("0.000"),
              v > .25f && v < .30f);
        Fly(2f, .02f);
        Check("and keeps climbing", moveBackGround.speed > v);
        Begin(12);
        HitSlowdown.OnHit();
        Fly(1f, .01f);
        Check("from 12 a hit lands near 7 and climbs, not back to the start speed", moveBackGround.speed > .069f && moveBackGround.speed < .09f);
    }

    static void NoHitNoChange()
    {
        // invulnerable hits (post-hit i-frames, Shield, Cloak, Hazard Clear) never reach OnHit: collisionDetection's unshielded branch
        // is its only caller, so with no OnHit the speed is the ramp's alone. A boss-held speed or a world entry also refuses a hit.
        Begin(30);
        Fly(1f, 0f);
        Check("no hit, no slowdown", Hud() == 30 && !HitSlowdown.Easing);
        BossEncounter.ResetRun();
        Begin(30);
        string src = System.IO.File.ReadAllText("Assets/Scripts/Ship/HitSlowdown.cs");
        Check("a boss-held speed or a world entry refuses the hit",
              src.Contains("BossEncounter.SpeedLocked || WorldEntry.Active) return;"));
    }

    static void Tutorial()
    {
        Begin(30);
        startMenu.youAreInTutorial = true;
        HitSlowdown.OnHit();
        Fly(1f, 0f);
        Check("the tutorial is unaffected by a hit", Hud() == 30 && !HitSlowdown.Easing);
        startMenu.youAreInTutorial = false;
    }

    static void Wiring()
    {
        string col = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs"));
        Check("a hit is wired to the lost heart once, never in the tutorial or on the killing hit; a run begins clean",
              col.Contains("if (!TutorialCannotDie(gameObject) && lifeCounter < MAXLIFE) HitSlowdown.OnHit();") &&
              col.Contains("HitSlowdown.BeginRun();") &&
              col.IndexOf("HitSlowdown.OnHit();") == col.LastIndexOf("HitSlowdown.OnHit();"));
        Check("a world's arrival clears a pending ease (WorldManager keeps its start speed)",
              TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Gameplay/SpeedRamp.cs")).Contains("HitSlowdown.Clear();"));
    }
}
