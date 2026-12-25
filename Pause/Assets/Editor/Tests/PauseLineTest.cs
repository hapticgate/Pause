using UnityEngine;

// THE PAUSE LINE (PauseLine): a paid blink cuts every ordinary enemy between the lift and the landing.
//   mixed line   ordinary enemies are cut, nearest first, one after another; an elite on the line takes its 30 % once;
//                a boss its 8 % once per jump (not again if the landing took it); hostile shots are not cut
//   paid only    a free press and a no-pause blink draw no line and cut nothing
//   bounded      at most MaxCut a line; a cut pays the kill without the blink's +5; the score of the longest line is logged
//   the look     one thin slash, pooled, gone in a fifth of a second; no allocation per blink
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites PauseLineTest
public static class PauseLineTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PLINE] PASS  " : "[PLINE] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        EliteDef.ScaleOverride = 0;
        try
        {
            ALineThroughOrdinaryEnemies();
            PaidOnly();
            ElitesTakeTheirShareOnce();
            TheBossOncePerJump();
            ShotsAreNotCut();
            BoundedAndScored();
            ACrowdedBoard();
            TheSlash();
        }
        finally { PauseLine.Reset(); PauseFunFixture.Cleanup(); }
        Debug.Log("[PLINE] failures: " + fails);
        return fails;
    }

    static void Fresh() { PauseFunFixture.Fresh(); PauseLine.Reset(); }

    static readonly Vector3 From = new Vector3(-2f, -3f, 0f), To = new Vector3(2f, 3f, 0f);
    static Vector3 On(float u) { return Vector3.Lerp(From, To, u); }

    static void ALineThroughOrdinaryEnemies()
    {
        Fresh();
        var a = PauseFunFixture.Enemy(On(.25f));
        var b = PauseFunFixture.Enemy(On(.5f));
        var c = PauseFunFixture.Enemy(On(.7f));
        var aside = PauseFunFixture.Enemy(On(.5f) + new Vector3(1.6f, -1.2f, 0f));   // well off the path
        string word = null;
        BlinkWords.Hook = (w, p, col) => word = w;
        long before = RunScore.Total;
        TeleportFx.Play(From, To, BlinkKind.Paid);
        Check("three on the path are queued, nearest first; the one aside is not (" + PauseLine.LastQueued + ")", PauseLine.LastQueued == 3 && PauseLine.Pending == 3);
        Check("nothing breaks on the landing frame: they go one after another", a != null && b != null && c != null && PauseLine.Cuts == 0);
        Check("the count is said at once: TRIPLE", word == "TRIPLE");
        PauseLine.Advance(PauseLine.Stagger + .005f);
        Check("after one beat the nearest is cut", a == null && b != null && c != null && PauseLine.Cuts == 1);
        PauseLine.Advance(PauseLine.Stagger);
        PauseLine.Advance(PauseLine.Stagger);
        Check("... then the next, then the last", b == null && c == null && PauseLine.Cuts == 3 && PauseLine.Pending == 0);
        Check("the one off the path lives", aside != null);
        Check("each cut paid like a kill (" + (RunScore.Total - before) + " points)", RunScore.Total > before);
        BlinkWords.Hook = null;

        // the landing's own kill and the line's are one count
        Fresh();
        PauseFunFixture.Enemy(On(.4f));
        var landed = PauseFunFixture.Enemy(To + new Vector3(.2f, 0f, 0f));
        BlinkWords.Hook = (w, p, col) => word = w;
        word = null;
        TeleportFx.Play(From, To, BlinkKind.Paid);
        Check("one landed on, one on the line: DOUBLE; the landing's is not queued twice", word == "DOUBLE" && landed == null && PauseLine.LastQueued == 1);
        BlinkWords.Hook = null;

        // a victim something else killed in the meantime is not paid twice
        Fresh();
        var early = PauseFunFixture.Enemy(On(.4f));
        TeleportFx.Play(From, To, BlinkKind.Paid);
        TeleportFx.EraseCut(early);
        int kills = TeleportFx.Kills; long total = RunScore.Total;
        PauseLine.Advance(1f);
        Check("a queued victim that died meanwhile is skipped: no second kill, no second payment", TeleportFx.Kills == kills && RunScore.Total == total && PauseLine.Cuts == 0);

        // ... and one that is somewhere else by then (a pooled body flying again) is left alone
        Fresh();
        var moved = PauseFunFixture.Enemy(On(.4f));
        TeleportFx.Play(From, To, BlinkKind.Paid);
        moved.transform.position += new Vector3(0f, 5f, 0f);
        PauseLine.Advance(1f);
        Check("a queued body that is no longer where it was cut is left alone", moved != null && PauseLine.Cuts == 0);
    }

    static void PaidOnly()
    {
        Fresh();
        var a = PauseFunFixture.Enemy(On(.3f));
        var b = PauseFunFixture.Enemy(On(.6f));
        TeleportFx.Play(From, To, BlinkKind.Unpaid);
        TeleportFx.Play(From, To, BlinkKind.Free);
        PauseLine.Advance(1f);
        Check("a no-pause blink and a free press draw no line and cut nothing", a != null && b != null && PauseLine.Lines == 0 && PauseLine.Cuts == 0 && !PauseLine.SlashShowing);
        TeleportFx.Play(From, To, BlinkKind.Paid);
        PauseLine.Advance(1f);
        Check("the paid one cuts both", a == null && b == null && PauseLine.Lines == 1);
        Fresh();
        var near = PauseFunFixture.Enemy(new Vector3(.3f, 0f, 0f));
        TeleportFx.Play(Vector3.zero, new Vector3(.5f, 0f, 0f), BlinkKind.Paid);
        Check("a nudge under the minimum jump is not a line", near != null && PauseLine.Lines == 0);
    }

    static void ElitesTakeTheirShareOnce()
    {
        Fresh();
        var e = PauseFunFixture.Elite(On(.5f));
        float max = e.MaxHp;
        var after = PauseFunFixture.Enemy(On(.8f));
        TeleportFx.Play(From, To, BlinkKind.Paid);
        PauseLine.Advance(1f);
        Check("an elite on the line takes its existing 30 %, once (" + e.HpLeft + " of " + max + "), and is not cut", e != null && e.State != EliteState.Dead &&
              Mathf.Abs(e.HpLeft - max * (1f - PauseAttackTuning.EliteShare)) <= 1f && PauseLine.LastElites >= 1);
        Check("... the ordinary enemy behind it is cut all the same", after == null);
        // landing ON an elite with the line running through it: still one share
        Fresh();
        e = PauseFunFixture.Elite(To);
        max = e.MaxHp;
        TeleportFx.Play(From, To, BlinkKind.Paid);
        Check("landing on an elite the line also touches: one share, not two (" + e.HpLeft + ")", Mathf.Abs(e.HpLeft - max * (1f - PauseAttackTuning.EliteShare)) <= 1f);
    }

    static void TheBossOncePerJump()
    {
        Fresh();
        var b = PauseFunFixture.Boss();
        var body = PauseFunFixture.BossBody();
        Check("(setup: a fighting boss with a body)", b.State == BossEncounter.Phase.Fight && body != null);
        if (body == null) return;
        float max = b.MaxHp;
        Vector3 c = body.bounds.center;
        // through the boss, landing well past it
        TeleportFx.Play(c + new Vector3(-3f, -1.5f, 0f) * 1f, c + new Vector3(3f, 1.5f, 0f), BlinkKind.Paid);
        // (a big boss may also be inside the landing's own blast: either way the jump takes ONE share)
        Check("a line THROUGH the boss takes its 8 % once (" + b.HpLeft + " of " + max + ")", (PauseLine.LastHitBoss ^ TeleportFx.LastStrikeHitBoss) && Mathf.Abs(b.HpLeft - max * (1f - PauseAttackTuning.BossShare)) <= 26f);
        float left = b.HpLeft;
        // landing ON the boss with the line through it: the landing took it, the line does not take it again
        TeleportFx.Play(c + new Vector3(0f, -4f, 0f), c, BlinkKind.Paid);
        Check("landing on it: still one share for the jump, not two (" + b.HpLeft + ")", !PauseLine.LastHitBoss && TeleportFx.LastStrikeHitBoss && Mathf.Abs(left - b.HpLeft - max * PauseAttackTuning.BossShare) <= 26f);
        left = b.HpLeft;
        TeleportFx.Play(c + new Vector3(-3f, -1.5f, 0f), c + new Vector3(3f, 1.5f, 0f), BlinkKind.Unpaid);
        Check("an unpaid blink through it takes nothing", Mathf.Abs(b.HpLeft - left) < .01f);
    }

    static void ShotsAreNotCut()
    {
        Fresh();
        var shot = new GameObject("EliteShot", typeof(CircleCollider2D), typeof(EliteShotHitbox));
        shot.tag = "Enimey";
        shot.transform.position = On(.5f);
        shot.GetComponent<CircleCollider2D>().radius = .2f;
        ClearTarget.Ensure(shot);
        TeleportFx.Play(From, To, BlinkKind.Paid);
        PauseLine.Advance(1f);
        Check("a hostile shot on the line is not cut (a line through a wall of shots is no free pass)", shot != null && PauseLine.LastQueued == 0);
    }

    static void BoundedAndScored()
    {
        Fresh();
        var all = new GameObject[12];
        Vector3 a = new Vector3(0f, -4.5f, 0f), b = new Vector3(0f, 4.5f, 0f);
        for (int i = 0; i < 12; i++) all[i] = PauseFunFixture.Enemy(Vector3.Lerp(a, b, .08f + i * .065f));
        RunScore.OnPauseUsed();   // (movePlayer opens the pause's x2 window on a paid blink)
        long before = RunScore.Total;
        TeleportFx.Play(a, b, BlinkKind.Paid);
        PauseLine.Advance(2f);
        int dead = 0; foreach (var g in all) if (g == null) dead++;
        long line = RunScore.Total - before;
        Check("twelve in a row: one line cuts at most " + PauseLine.MaxCut + " (" + dead + " died)", PauseLine.LastQueued == PauseLine.MaxCut && PauseLine.Cuts == PauseLine.MaxCut && dead >= PauseLine.MaxCut);
        // the same eight shot one by one in the same window, for comparison
        Fresh();
        RunScore.OnPauseUsed();
        long start = RunScore.Total;
        for (int i = 0; i < dead; i++) { var g = PauseFunFixture.Enemy(new Vector3(0f, i * .5f, 0f)); collisionDetection.AwardDestroyedTarget(g, 0); Object.DestroyImmediate(g); }
        long shot = RunScore.Total - start;
        Debug.Log("[PLINE] the longest line (" + dead + " aliens, a rising chain, the pause's x2 window): " + line + " points; the same kills by gunfire in that window: " + shot);
        Check("a cut pays what the same kill by gunfire pays in the pause's window, no more (" + line + " vs " + shot + ")", line <= shot + ScoreRules.Teleport + 1 && line > 0);
        Check("no blink bonus on a cut (only what the ship lands on is blinked onto)", TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Ship/TeleportFx.cs")).Contains("collisionDetection.AwardDestroyedTarget(go, 0);"));
    }

    static void ACrowdedBoard()
    {
        Fresh();
        for (int i = 0; i < 200; i++)
        {
            var dust = new GameObject("dust", typeof(CircleCollider2D));
            dust.tag = "pickUp";
            dust.GetComponent<CircleCollider2D>().isTrigger = true;
            dust.GetComponent<CircleCollider2D>().radius = .1f;
            dust.transform.position = On(.05f + .6f * i / 200f);
        }
        var far = PauseFunFixture.Enemy(On(.75f));
        TeleportFx.Play(From, To, BlinkKind.Paid);
        PauseLine.Advance(1f);
        Check("200 dust pieces on the line do not crowd out the enemy past them (" + PauseLine.LastQueued + " queued)", far == null && PauseLine.Cuts == 1);
    }

    static void TheSlash()
    {
        Fresh();
        while (!PauseLine.Prewarm()) { }
        TeleportFx.Play(From, To, BlinkKind.Paid);
        var s = PauseLine.Slash;
        Check("one slash is shown", s != null && PauseLine.SlashShowing);
        if (s == null) return;
        float length = s.transform.localScale.x, width = s.bounds.size.magnitude > 0f ? PauseLine.SlashWidth : 0f;
        Check("it is a hair: " + PauseLine.SlashWidth + " u wide, " + length.ToString("0.00") + " u long, pale, alpha " + PauseLine.SlashAlpha, PauseLine.SlashWidth <= .05f && width > 0f && s.color.a <= .75f && !WorldCue.IsPink(s.color));
        float jump = Vector3.Distance(From, To);
        Check("it stops short of the landing: never across the hull", length <= jump - .4f);
        Check("it is drawn under the blink's flares", s.sortingOrder < 60);
        PauseLine.Advance(PauseLine.SlashSeconds * .5f);
        bool fading = PauseLine.SlashShowing && s.color.a < PauseLine.SlashAlpha * .5f;
        PauseLine.Advance(PauseLine.SlashSeconds);
        Check("it fades and is gone in " + PauseLine.SlashSeconds + " s", fading && !PauseLine.SlashShowing);
        var first = s;
        TeleportFx.Play(From, To, BlinkKind.Paid);
        Check("the next blink reuses the same sprite", PauseLine.Slash == first && PauseLine.SlashShowing);
        PauseLine.Advance(1f);
        long bytes = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 20; i++) { PauseLine.Cut(From, To, false); PauseLine.Advance(.3f); } });
        Check("twenty lines allocate nothing (" + bytes + " B)", bytes <= 0);
    }
}
