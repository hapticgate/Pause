using UnityEngine;

// PERFECT PAUSE (PerfectPause): a lift in the last instant before a hit that would really have landed is not spent.
//   the timing   a threat measured on course for the hull within Window (0.14 s) makes the lift perfect; one that is
//                slower, passing by, moving away, not yet measured, a pickup or scenery does not
//   not spent    the resume spends nothing, opens the x2 window, counts as a pause for the per-world achievements,
//                feeds no refund; the slam reads PERFECT!! with no -1
//   no farming   one per enemy / shot, a cooldown between two, never while the ship could not be hurt, never on a
//                press the game made free
//   none left    the world still stops: one pause is lent and taken back by the resume (0 before, 0 after)
//   the roll     exactly one barrel roll, away from the threat, a look only (no shield), none over a roll already running
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites PerfectPauseTest
public static class PerfectPauseTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PERFECT] PASS  " : "[PERFECT] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static int frame;
    static float clock;
    static readonly Vector2 Ship = new Vector2(0f, -2.5f);

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            TheGeometry();
            ALiftInTheLastInstant();
            NotOnHarmlessThings();
            NoFarming();
            NotSpent();
            WithNoneLeft();
            ALentPauseBuysNothing();
            TappingFarmsNothing();
            TheSlamSaysSo();
            TheWordKeepsOffTheShip();
            TheRoll();
            Wiring();
        }
        finally { PauseSlam.TestForceFree = false; PauseFunFixture.Cleanup(); }
        Debug.Log("[PERFECT] failures: " + fails);
        return fails;
    }

    // The word's place on four screens with the ship high, middle and low (the sizes PauseSlam uses there).
    static void TheWordKeepsOffTheShip()
    {
        foreach (var screen in new[] { new Vector2(480f, 854f), new Vector2(1080f, 2520f), new Vector2(948f, 1048f), new Vector2(1100f, 800f) })
            foreach (float high in new[] { .78f, .5f, .14f })
            {
                var safe = new Rect(0f, 0f, screen.x, screen.y);
                float font = PauseSlam.FontPxFor(screen, screen.y / 640f);
                var half = new Vector2(font * 4.2f, font * .85f);
                if (half.x * 2f > screen.x) half.x = screen.x * .48f;
                float unit = screen.y / 13f;   // one world unit of the flight view
                var ship = new Rect(screen.x * .5f - unit * .9f, screen.y * high - unit * .9f, unit * 1.8f, unit * 1.8f);
                var board = new Rect(screen.x * .05f, screen.y * .86f, screen.x * .9f, screen.y * .14f);
                var bar = new Rect(screen.x * .2f, screen.y * .83f, screen.x * .6f, screen.y * .025f);
                var threat = new Rect(ship.center.x, ship.yMax - unit * .2f, unit * .5f, unit * .5f);
                Vector2 at = PauseSlam.PerfectPlace(half, safe, ship, new[] { board, bar }, threat, font * .3f);
                var word = new Rect(at - half, half * 2f);
                bool inside = word.xMin >= -.5f && word.yMin >= -.5f && word.xMax <= screen.x + .5f && word.yMax <= screen.y + .5f;
                Check(screen.x + "x" + screen.y + ", ship at " + high + ": PERFECT!! is on screen, clear of the ship, the HUD and the threat (" + word + " vs ship " + ship + ")",
                      inside && !word.Overlaps(ship) && !word.Overlaps(board) && !word.Overlaps(bar) && !word.Overlaps(threat));
                if (high < .6f) Check("... and above the ship, where there is room", at.y > ship.yMax);
            }
        Fresh();
        var enemy = PauseFunFixture.Enemy(Ship + new Vector2(0f, .6f));
        Fly(enemy, Ship + new Vector2(0f, .6f), new Vector2(0f, -4f));
        var cam = Camera.main;
        if (cam != null)
        {
            PauseSlam.OnPaused(null);
            Check("the live slam keeps its PERFECT!! off the ship it frames (" + PauseSlam.LastWordRect + " vs " + PauseSlam.LastShipRect + ")",
                  PauseSlam.ShownCaption == PerfectPause.Caption && !PauseSlam.LastWordRect.Overlaps(PauseSlam.LastShipRect));
        }
        PauseSlam.OnResumed();
    }

    static void Fresh(int pauses = 3)
    {
        PauseFunFixture.Fresh();
        frame = 100; clock = 50f;
        PerfectPause.FrameOverride = () => frame;
        PerfectPause.ClockOverride = () => clock;
        PerfectPause.VulnerableOverride = () => true;
        PerfectPause.BeginRun();
        score.pauseCounter = pauses;
        PerfectPause.NotePress();   // (the finger has been flying a second: what a lift with no pauses asks for)
        clock += 1f;
        var ship = new GameObject("ship1", typeof(SpriteRenderer));
        ship.transform.position = Ship;
        AltitudeShipFx.ShipOverride = ship;
    }

    // Two steering frames with `body` moving at `velocity`, ending at `end`: the tracker has measured it.
    static void Fly(GameObject body, Vector2 end, Vector2 velocity, float dt = 1f / 60f)
    {
        body.transform.position = end - velocity * dt;
        frame++; clock += dt;
        PerfectPause.Track(Ship, dt);
        body.transform.position = end;
        frame++; clock += dt;
        PerfectPause.Track(Ship, dt);
    }

    static void Press() { PerfectPause.NotePress(); frame++; PerfectPause.NotePress(); }

    static GameObject Threat(Vector2 at)
    {
        var go = PauseFunFixture.Enemy(at);
        go.GetComponent<ClearTarget>().SetRadius(.3f);
        return go;
    }

    static void TheGeometry()
    {
        Check("the window is 0.12 - 0.15 s (" + PerfectPause.Window + ")", PerfectPause.Window >= .12f && PerfectPause.Window <= .15f);
        Check("head on, 1 u away at 10 u/s, reach .5: touches in .05 s", Mathf.Abs(PerfectPause.TimeToTouch(new Vector2(0f, 1f), new Vector2(0f, -10f), .5f, .14f) - .05f) < 1e-3f);
        Check("the same at 2 u/s: .25 s, outside the window", PerfectPause.TimeToTouch(new Vector2(0f, 1f), new Vector2(0f, -2f), .5f, .14f) < 0f);
        Check("passing .6 to the side: never touches", PerfectPause.TimeToTouch(new Vector2(.6f, 1f), new Vector2(0f, -10f), .5f, .14f) < 0f);
        Check("moving away: no", PerfectPause.TimeToTouch(new Vector2(0f, .6f), new Vector2(0f, 10f), .5f, .14f) < 0f);
        Check("standing still next to the hull: no", PerfectPause.TimeToTouch(new Vector2(0f, .6f), Vector2.zero, .5f, .14f) < 0f);
        Check("already touching: now", PerfectPause.TimeToTouch(new Vector2(0f, .3f), new Vector2(0f, -1f), .5f, .14f) == 0f);
    }

    static void ALiftInTheLastInstant()
    {
        Fresh();
        var t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));   // .68 u clear of the touch at 6 u/s: .12 s
        Check("the tracker sees it (" + PerfectPause.Tracked + " near the hull)", PerfectPause.Tracked == 1 && PerfectPause.ThreatOnCourse() == 0);
        Check("a lift now is PERFECT", PerfectPause.OnLift() && PerfectPause.Armed && PerfectPause.Count == 1);
        Check("asked again on the same lift (PauseSlam asks too): the same answer, counted once", PerfectPause.OnLift() && PerfectPause.Count == 1);

        Fresh();
        t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(0f, 1.9f), new Vector2(0f, -6f));   // .23 s away
        Check("a lift a quarter second early is an ordinary pause", !PerfectPause.OnLift() && !PerfectPause.Armed);

        Fresh();
        t = Threat(Ship + new Vector2(.9f, 1.2f));
        Fly(t, Ship + new Vector2(.9f, 1.2f), new Vector2(0f, -6f));
        Check("a shot flying past the wingtip is not a hit that would have landed", !PerfectPause.OnLift());

        Fresh();
        t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(-1f, .45f), new Vector2(6f, -2.5f));   // an aimed shot from the side
        Check("a shot aimed from the side, measured, counts as well", PerfectPause.OnLift());

        Fresh();
        t = Threat(Ship + new Vector2(0f, 1.2f));
        frame++; PerfectPause.Track(Ship, 1f / 60f);   // seen once only: no velocity yet
        Check("a threat seen for a single frame has no measured course: no", !PerfectPause.OnLift());

        Fresh();
        t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        frame += 30;   // the ship has not been steered for half a second (a cinematic, a popup)
        Check("a lift when the ship was not being steered just before: no", !PerfectPause.OnLift());
    }

    static void NotOnHarmlessThings()
    {
        Fresh();
        var pickup = new GameObject("dust", typeof(CircleCollider2D));
        pickup.tag = "pickUp";
        ClearTarget.Ensure(pickup);
        Fly(pickup, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        Check("star dust about to be caught is not a threat", PerfectPause.Tracked == 0 && !PerfectPause.OnLift());

        Fresh();
        var scenery = Threat(Ship + new Vector2(0f, 3f));
        scenery.GetComponent<ClearTarget>().Scenery = true;
        Fly(scenery, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        Check("scenery is not a threat", !PerfectPause.OnLift());

        Fresh();
        var t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        PerfectPause.VulnerableOverride = () => false;
        Check("with a shield / cloak / i-frames up nothing would have landed: no", !PerfectPause.OnLift());
        PerfectPause.VulnerableOverride = null;
        collisionDetection.atomCheck = true;
        bool shielded = !PerfectPause.Vulnerable;
        collisionDetection.atomCheck = false;
        PlayerInvuln.BeginPauseSafe();
        bool safe = !PerfectPause.Vulnerable;
        PlayerInvuln.Reset();
        Check("... the real rule: the blue shield and the safe window both rule it out, a bare hull does not", shielded && safe && PerfectPause.Vulnerable);

        Fresh();
        t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        buttonClicks.playerDied = true;
        bool dead = PerfectPause.OnLift();
        buttonClicks.playerDied = false;
        Check("not when dead", !dead);
    }

    static void NoFarming()
    {
        Fresh();
        var t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        Check("(the first is perfect)", PerfectPause.OnLift());
        Press();
        clock += PerfectPause.Cooldown + .1f;
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        Check("the SAME enemy never gives a second perfect", !PerfectPause.OnLift() && PerfectPause.Count == 1);
        Press();
        var other = Threat(Ship + new Vector2(0f, 3f));
        t.transform.position = new Vector3(9f, 9f, 0f);
        clock -= PerfectPause.Cooldown;   // (as if the second came right after the first)
        Fly(other, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        clock = 50f + .5f;
        Check("another enemy inside the " + PerfectPause.Cooldown + " s cooldown: no", !PerfectPause.OnLift());
        Press();
        clock = 60f;
        Fly(other, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        Check("... after it: yes", PerfectPause.OnLift() && PerfectPause.Count == 2);
        Press();
        clock += PerfectPause.MemorySeconds + 1f;
        Fly(other, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        Check("a pooled body flying again as another enemy, " + PerfectPause.MemorySeconds + " s on, counts again", PerfectPause.OnLift());
    }

    static void NotSpent()
    {
        Fresh(3);
        var t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        PerfectPause.OnLift();
        Check("the blink of a perfect lift is a paid one", PauseBlink.Current() == BlinkKind.Paid);
        bool lent;
        bool took = PerfectPause.TakeForResume(out lent);
        Check("the resume takes it: nothing to spend, nothing lent (3 pauses stay 3)", took && !lent && score.pauseCounter == 3);
        Check("... only once", !PerfectPause.TakeForResume(out lent));
        Check("still armed for the rest of that frame (movePlayer may run after score)", PerfectPause.Armed);
        PerfectPause.NotePress();
        Check("... and through the press's first frame", PerfectPause.Armed);
        frame++;
        PerfectPause.NotePress();
        Check("... then it is over", !PerfectPause.Armed);
        string src = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Core/score.cs"));
        int take = src.IndexOf("PerfectPause.TakeForResume"), spend = src.IndexOf("pauseCounter = pauseCounter - 1;"), stasis = src.IndexOf("AtomFusions.ConsumeFreePause()");
        Check("score: a perfect resume returns before the spend (and before a STASIS free pause is used up)", take > 0 && take < stasis && take < spend);
        string block = src.Substring(take, stasis - take);
        Check("... it opens the x2 window and counts for the pause achievements, and feeds no refund", block.Contains("RunScore.OnPauseUsed()") && block.Contains("AchievementTracker.OnPauseSpent()") && !block.Contains("PowerUpRefund"));
    }

    static void WithNoneLeft()
    {
        Fresh(0);
        var t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        Check("none left, a perfect lift: one pause is lent so the world stops", PerfectPause.OnLift() && score.pauseCounter == 1 && PerfectPause.Lent == 1);
        Check("... the HUD still reads 0", PauseSlam.ShownPauses(score.pauseCounter) == 0);
        bool lent;
        PerfectPause.TakeForResume(out lent);
        if (lent) score.pauseCounter--;   // (score.pauseCounterFunction's line)
        Check("the resume takes it back: 0 before, 0 after", lent && score.pauseCounter == 0 && PerfectPause.Lent == 0);
        Press();

        Fresh(0);
        t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        PerfectPause.OnLift();
        Press();   // the press was one of the game's free ones: no resume took the lent pause
        Check("a lent pause no resume took back is taken back anyway: it can never be kept", score.pauseCounter == 0 && !PerfectPause.Armed);

        Fresh(0);
        t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(0f, 1.9f), new Vector2(0f, -6f));
        Check("none left and NOT perfect: nothing is lent, the world runs on", !PerfectPause.OnLift() && score.pauseCounter == 0);
    }

    static void ALentPauseBuysNothing()
    {
        Fresh(0);
        var t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        PerfectPause.OnLift();
        Check("a lent pause buys no reroll and pays for no pick", score.pauseCounter == 1 && !DronePicks.RerollHasPause && !score.SpendPauseForPick() && score.pauseCounter == 1);
        Press();
        score.pauseCounter = 2;
        Check("... a pause of the pilot's own still does", DronePicks.RerollHasPause);

        Fresh(0);
        t = Threat(Ship + new Vector2(0f, 3f));
        PerfectPause.BeginRun();
        PerfectPause.NotePress();
        clock += PerfectPause.ZeroPauseHold * .5f;
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        Check("none left, a finger down under " + PerfectPause.ZeroPauseHold + " s: no", !PerfectPause.OnLift());
        Press();
        clock += 1f;
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        Check("... and that refused lift started the cooldown", !PerfectPause.OnLift() && score.pauseCounter == 0);
        Press();
        clock += PerfectPause.Cooldown + .1f;
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        Check("... flying normally again, one good lift saves", PerfectPause.OnLift());
    }

    // A finger tapping (one frame up, the rest of each period down) while shots rain on the hull, in an ordinary run and in a
    // boss fight, with none and with three pauses. The spend is score's own order: a perfect resume, else one pause.
    static void TappingFarmsNothing()
    {
        const float dt = 1f / 60f;
        foreach (bool boss in new[] { false, true })
            foreach (int pauses in new[] { 0, 3 })
                foreach (int ms in new[] { 60, 100, 200, 400 })
                {
                    Fresh(pauses);
                    PerfectPause.BeginRun();   // (a cold finger: nothing but the tapping)
                    var fight = boss ? PauseFunFixture.Boss() : null;
                    float hp = fight != null ? fight.HpLeft : 0f;
                    int period = Mathf.Max(2, Mathf.RoundToInt(ms / 1000f / dt));
                    var shots = new System.Collections.Generic.List<GameObject>();
                    bool lifted = false;
                    for (int f = 0; f < 600; f++)
                    {
                        frame++; clock += dt;
                        if (f % 9 == 0) shots.Add(Threat(Ship + new Vector2(0f, 1.6f)));
                        if (f % period == period - 1)
                        {
                            lifted = true;
                            if (PerfectPause.OnLift() && fight != null) TeleportFx.Play(new Vector3(-2f, -3f, 0f), fight.Actor.transform.position, PauseBlink.Current());
                            continue;
                        }
                        foreach (var s in shots) if (s != null) s.transform.position += new Vector3(0f, -6f * dt, 0f);
                        for (int k = shots.Count - 1; k >= 0; k--)
                            if (shots[k] == null || shots[k].transform.position.y < Ship.y - .3f) { if (shots[k] != null) Object.DestroyImmediate(shots[k]); shots.RemoveAt(k); }
                        if (lifted)
                        {
                            if (PerfectPause.TakeForResume(out bool lent)) { if (lent) score.pauseCounter--; }
                            else if (score.pauseCounter > 0) score.pauseCounter--;
                            lifted = false;
                        }
                        else PerfectPause.Track(Ship, dt);
                        PerfectPause.NotePress();
                    }
                    int most = pauses > 0 ? 1 : 0;
                    Check((boss ? "boss, " : "") + pauses + " pauses, tapping every " + ms + " ms for 10 s: " + PerfectPause.Count + " perfects (at most " + most + ")" +
                          (fight != null ? ", boss health lost " + (hp - fight.HpLeft) : ""),
                          PerfectPause.Count <= most && score.pauseCounter == 0 && (fight == null || hp - fight.HpLeft <= most * hp * PauseAttackTuning.BossShare + 26f));
                    foreach (var s in shots) if (s != null) Object.DestroyImmediate(s);
                }
    }

    static void TheSlamSaysSo()
    {
        Fresh(3);
        var t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(0f, 1.2f), new Vector2(0f, -6f));
        PauseSlam.OnPaused(null);
        Check("the slam reads " + PerfectPause.Caption, PauseSlam.Active && PauseSlam.ShownCaption == PerfectPause.Caption && PerfectPause.Caption == "PERFECT!!");
        PauseSlam.Advance(PauseSlam.MinusDelay + PauseSlam.TickDelay + .05f);
        Check("... with no -1, and the count does not tick down", !PauseSlam.MinusVisible && !PauseSlam.Pending && PauseSlam.ShownPauses(3) == 3);
        PauseSlam.OnResumed();
        Press();
        Fly(t, Ship + new Vector2(0f, 1.9f), new Vector2(0f, -6f));
        PauseSlam.OnPaused(null);
        Check("the next ordinary lift reads PAUSED!! again, with its -1", PauseSlam.ShownCaption == PauseSlam.Caption && PauseSlam.Pending);
        PauseSlam.OnResumed();
        PauseSlam.Advance(1f);
    }

    static void TheRoll()
    {
        Fresh(3);
        AltitudeShipFx.ResetCounters();
        int rolls = AltitudeShipFx.Rolls;
        var t = Threat(Ship + new Vector2(0f, 3f));
        Fly(t, Ship + new Vector2(.2f, 1.2f), new Vector2(0f, -6f));   // a threat on the right
        PerfectPause.OnLift();
        Check("a perfect starts exactly one roll", AltitudeShipFx.Rolls == rolls + 1 && AltitudeShipFx.Cosmetic && PerfectPause.Rolls == 1 && AltitudeShipFx.Rolling == AltitudeShipFx.Roll.Full);
        Check("... away from the threat: it was on the right, the ship rolls left", AltitudeShipFx.RollDirection == 1 && PerfectPause.LastRollDirection == 1);
        Check("... it is only a look: no roll shield", !AltitudeShipFx.RollShield);
        var ship = AltitudeShipFx.ShipOverride;
        var hull = ship.GetComponent<SpriteRenderer>();
        Time.timeScale = 0f;
        AltitudeShipFx.StepCosmetic(.05f);
        AltitudeShipFx.StepCosmetic(.05f);
        Time.timeScale = 1f;
        Check("it turns on real time through the freeze (" + AltitudeShipFx.RollDegrees.ToString("0") + " degrees after 0.1 s)", AltitudeShipFx.RollDegrees > 5f && AltitudeShipFx.StandIn != null && !hull.enabled);
        // the finger comes back early: it finishes in flight, in its own time
        Press();
        for (int i = 0; i < 20 && AltitudeShipFx.Rolling != AltitudeShipFx.Roll.None; i++) AltitudeShipFx.StepCosmetic(.05f);
        Check("it finishes in " + AltitudeShipFx.PerfectRollSeconds + " s (quicker than the dive's " + AltitudeTuning.RollSeconds + ") and leaves the hull upright and drawn",
              AltitudeShipFx.Rolling == AltitudeShipFx.Roll.None && AltitudeShipFx.StandIn == null && hull.enabled && !AltitudeShipFx.Pose.on &&
              AltitudeShipFx.PerfectRollSeconds >= .45f && AltitudeShipFx.PerfectRollSeconds <= .6f && AltitudeShipFx.PerfectRollSeconds < AltitudeTuning.RollSeconds);
        Check("the ship itself was never turned, scaled or moved: only its drawing", ship.transform.localScale == Vector3.one && ship.transform.rotation == Quaternion.identity && (Vector2)ship.transform.position == Ship);

        // a threat on the left rolls it right
        clock += 5f;
        var left = Threat(Ship + new Vector2(0f, 3f));
        t.transform.position = new Vector3(9f, 9f, 0f);
        Fly(left, Ship + new Vector2(-.2f, 1.2f), new Vector2(0f, -6f));
        PerfectPause.OnLift();
        Check("a threat on the left rolls it right", AltitudeShipFx.RollDirection == -1);
        for (int i = 0; i < 20; i++) AltitudeShipFx.StepCosmetic(.05f);
        Press();

        // no second roll over the dive's
        clock += 5f;
        AltitudeShipFx.BeginRoll(AltitudeShipFx.Roll.Full, 1);
        int before = AltitudeShipFx.Rolls;
        var third = Threat(Ship + new Vector2(0f, 3f));
        left.transform.position = new Vector3(9f, 9f, 0f);
        Fly(third, Ship + new Vector2(.2f, 1.2f), new Vector2(0f, -6f));
        bool perfect = PerfectPause.OnLift();
        Check("a perfect during the dive's roll is still perfect, but starts no second roll and leaves the dive's roll its shield",
              perfect && AltitudeShipFx.Rolls == before && !AltitudeShipFx.Cosmetic && AltitudeShipFx.RollShield);
        AltitudeShipFx.Reset();
    }

    static void Wiring()
    {
        string ship = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Ship/movePlayer.cs"));
        Check("movePlayer tracks while steering, asks on the lift and turns the roll on real time", ship.Contains("PerfectPause.Track(") && ship.Contains("PerfectPause.OnLift()") && ship.Contains("AltitudeShipFx.StepCosmetic("));
        string tracker = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Achievements/AchievementTracker.cs"));
        Check("the hidden achievement's own dodge probe is untouched", tracker.Contains("pause_perfect_dodge") && tracker.Contains("DodgeSurviveSeconds") && !tracker.Contains("PerfectPause"));
        string hit = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs"));
        Check("collisionDetection still asks only RollShield (which a perfect roll never raises)", hit.Contains("AltitudeShipFx.RollShield") && !hit.Contains("AltitudeShipFx.Cosmetic"));
        long bytes = 0;
        Fresh();
        var t = Threat(Ship + new Vector2(0f, 1.5f));
        bytes = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 200; i++) { frame++; PerfectPause.Track(Ship, 1f / 60f); } });
        Check("tracking allocates nothing (" + bytes + " B over 200 frames)", bytes <= 0);
    }
}
