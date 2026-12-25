using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// SO CLOSE (SoClose, DeathPanelView): one TRUE line on the death panel, or nothing.
//   truthful   each line states a fact of the run and only inside its threshold; a boss's percent is rounded UP (never 0 %);
//              a fusion that has not been found is "??? FUSION", never its name; a practice run and a run with nothing
//              close show NOTHING
//   one line   the most painful true one wins: boss, fusion, evolution, score, dust
//   it fits    on the BREAKDOWN card's title row: right of the title, inside the card, over no row, in every world's
//              frame, with the widest numbers; the REVIVE card and YOU CHOOSE NOW draw on their own layers above it
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites SoCloseTest
public static class SoCloseTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SOCLOSE] PASS  " : "[SOCLOSE] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Truthful();
            ReadsTheRun();
            EditorSceneManager.OpenScene("Assets/Scenes/gameS1.unity", OpenSceneMode.Single);
            OnThePanel();
        }
        finally { PauseFunFixture.Cleanup(); }
        Debug.Log("[SOCLOSE] failures: " + fails);
        return fails;
    }

    static SoClose.Facts Ranked(long score, long best) { return new SoClose.Facts { ranked = true, score = score, bestAtStart = best }; }

    static void Truthful()
    {
        Check("nothing close: nothing is shown", SoClose.Pick(Ranked(1000, 5000)) == null && SoClose.Pick(new SoClose.Facts()) == null);

        var f = Ranked(1000, 5000); f.bossFight = true; f.bossLeft01 = .118f;
        Check("a boss with 11.8 % left: \"" + SoClose.Pick(f) + "\" (rounded up, never flattered)", SoClose.Pick(f) == "BOSS HAD 12% LEFT");
        f.bossLeft01 = .004f;
        Check("... with 0.4 % left it reads 1 %, never 0 %", SoClose.Pick(f) == "BOSS HAD 1% LEFT" && SoClose.BossPercent(.004f) == 1);
        f.bossLeft01 = .25f;
        Check("... exactly a quarter left still counts", SoClose.Pick(f) == "BOSS HAD 25% LEFT");
        f.bossLeft01 = .26f;
        Check("... 26 % left is not close: no line", SoClose.Pick(f) == null);
        f.bossLeft01 = .1f; f.bossFight = false;
        Check("... and not when the run did not end in a boss fight", SoClose.Pick(f) == null);

        f = Ranked(1000, 5000); f.fusionReady = true; f.fusionFound = false; f.fusionName = "Storm Lance";
        Check("a ready fusion never found before stays ???: \"" + SoClose.Pick(f) + "\"", SoClose.Pick(f) == "1 CARD FROM ??? FUSION" && !SoClose.Pick(f).Contains("STORM"));
        f.fusionFound = true;
        Check("... once found, its name: \"" + SoClose.Pick(f) + "\"", SoClose.Pick(f) == "1 CARD FROM STORM LANCE");
        f.fusionName = "A Fusion With A Name Far Too Long For The Row";
        Check("... a name too long for the row is not cut off: the line falls back to ??? FUSION", SoClose.Pick(f) == "1 CARD FROM ??? FUSION");

        f = Ranked(1000, 5000); f.evolutionReady = true; f.evolutionName = "Railgun";
        Check("a ready evolution: \"" + SoClose.Pick(f) + "\"", SoClose.Pick(f) == "1 CARD FROM RAILGUN");

        Check("340 under the best of 5,000: \"" + SoClose.Pick(Ranked(4660, 5000)) + "\"", SoClose.Pick(Ranked(4660, 5000)) == "340 FROM YOUR BEST");
        Check("exactly 10 % under still counts, 10 % and one point does not", SoClose.Pick(Ranked(4500, 5000)) == "500 FROM YOUR BEST" && SoClose.Pick(Ranked(4499, 5000)) == null);
        Check("big numbers keep their separators: \"" + SoClose.Pick(Ranked(1234567 - 12345, 1234567)) + "\"", SoClose.Pick(Ranked(1234567 - 12345, 1234567)) == "12,345 FROM YOUR BEST");
        f = Ranked(5200, 5000); f.newBest = true;
        Check("a new best is not a near miss", SoClose.Pick(f) == null);
        Check("a first run (no best yet) has nothing to miss", SoClose.Pick(Ranked(900, 0)) == null);
        f = Ranked(4900, 5000); f.ranked = false;
        Check("an unranked (developer) run says nothing about a best", SoClose.Pick(f) == null);

        f = Ranked(100, 5000); f.hasNextPrice = true; f.nextPrice = 4000f; f.wallet = 3650.2f;
        Check("349.8 dust short of the next upgrade: \"" + SoClose.Pick(f) + "\" (rounded up)", SoClose.Pick(f) == "350 DUST FROM NEXT UPGRADE");
        f.wallet = 3599f;
        Check("... 401 short of 4,000 is over 10 %: no line", SoClose.Pick(f) == null);
        f.wallet = 4200f;
        Check("... and none when it can already be bought", SoClose.Pick(f) == null);

        // one line: the order
        f = Ranked(4900, 5000);
        f.bossFight = true; f.bossLeft01 = .2f; f.fusionReady = true; f.evolutionReady = true; f.evolutionName = "Railgun"; f.hasNextPrice = true; f.nextPrice = 100f; f.wallet = 95f;
        Check("everything close at once: the boss wins", SoClose.Pick(f).StartsWith("BOSS HAD"));
        f.bossFight = false;
        Check("... then the fusion", SoClose.Pick(f) == "1 CARD FROM ??? FUSION");
        f.fusionReady = false;
        Check("... then the evolution", SoClose.Pick(f) == "1 CARD FROM RAILGUN");
        f.evolutionReady = false;
        Check("... then the score", SoClose.Pick(f) == "100 FROM YOUR BEST");
        f.score = 100;
        Check("... then the dust", SoClose.Pick(f) == "5 DUST FROM NEXT UPGRADE");
        f.practice = true; f.bossFight = true;
        Check("a practice run shows nothing, whatever was close", SoClose.Pick(f) == null);

        bool fits = true;
        foreach (var line in new[] { "BOSS HAD 100% LEFT", "1 CARD FROM " + RosterHints.FusionUnknown, "9,999,999 FROM YOUR BEST", "30000 DUST FROM NEXT UPGRADE" })
            fits &= line.Length <= SoClose.MaxChars;
        Check("every line is short (at most " + SoClose.MaxChars + " characters shown)", fits && SoClose.MaxChars <= 28);
    }

    static void ReadsTheRun()
    {
        PauseFunFixture.Fresh();
        var b = PauseFunFixture.Boss();
        Check("(setup: a fighting boss)", b.State == BossEncounter.Phase.Fight);
        float max = b.MaxHp;
        int guard = 0;
        while (b.HpLeft > max * .2f && guard++ < 40) b.PauseHit(Vector3.zero);
        float left = b.HpLeft / max;
        var alive = SoClose.Read(false, true, false, 100, 5000, 0f);
        Check("the pilot alive in the fight: no boss fact yet", !alive.bossFight);
        buttonClicks.playerDied = true;
        b.Step(.02f, 1f);
        var facts = SoClose.Read(false, true, false, 100, 5000, 0f);
        buttonClicks.playerDied = false;
        Check("death in the fight: the boss's real health left is read (" + (facts.bossLeft01 * 100f).ToString("0.0") + " % of " + max + ")",
              b.State == BossEncounter.Phase.Aborted && facts.bossFight && Mathf.Abs(facts.bossLeft01 - left) < 1e-4f && left > 0f && left <= .2f);
        string line = SoClose.Pick(facts);
        Check("... and the line says exactly that, rounded up: \"" + line + "\"", line == "BOSS HAD " + Mathf.CeilToInt(left * 100f - 1e-4f) + "% LEFT");
        PauseFunFixture.Fresh();
        var none = SoClose.Read(false, true, false, 100, 5000, 0f);
        Check("no boss, no squad: no boss fact, no fusion, no evolution", !none.bossFight && !none.fusionReady && !none.evolutionReady);
        Check("the reader never breaks the panel: a line or null", SoClose.ForThisRun(false, true, false, 100, 5000, 0f) == null || SoClose.ForThisRun(false, true, false, 100, 5000, 0f).Length > 0);
        string src = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Gameplay/playerIsDead.cs"));
        Check("the death panel is given it from the run's own state", src.Contains("results.soClose = SoClose.ForThisRun("));
    }

    static void OnThePanel()
    {
        var parts = new RunScore.Breakdown
        {
            distance = 999999, kills = 999999, dust = 99999, atoms = 9999, teleports = 9999,
            bosses = 99999, worlds = 99999, deathCombo = 99999, deathComboKills = 99,
            killCount = 999, dustCount = 999, atomCount = 99, teleportCount = 99, bossCount = 9, worldCount = 9,
        };
        // (a built panel adopts the scene's own Texts: every build starts from the scene again)
        System.Func<string, DeathPanelView> build = text =>
        {
            EditorSceneManager.OpenScene("Assets/Scenes/gameS1.unity", OpenSceneMode.Single);
            var canvas = SceneUtil.FindAny("PopUpCanvas");
            var best = SceneUtil.FindAny("playerDeadHighestSpeed").GetComponent<Text>();
            var run = SceneUtil.FindAny("deathSpeedReachedThisRoundText").GetComponent<Text>();
            var dust = SceneUtil.FindAny("playerDeadHighScore").GetComponent<Text>();
            var replay = SceneUtil.FindAny("Replay").GetComponent<Button>();
            var menu = SceneUtil.FindAny("MainMenu").GetComponent<Button>();
            return DeathPanelView.Build(canvas.transform, best, run, dust, replay, menu, new DeathPanelView.Results
            {
                score = 9999999, bestScore = 9999999, ranked = true, parts = parts, dustAtStart = 99987.70f, dustWon = 59999f, dustBonus = 19999f, soClose = text,
            });
        };
        var view = build(null);
        view.Skip();
        Check("nothing close: the panel has no such line at all", view.SoCloseText == null && view.Panel.Find("Card1/" + DeathPanelView.SoCloseName) == null);

        string[] lines = { "BOSS HAD 12% LEFT", "1 CARD FROM ??? FUSION", "9,999,999 FROM YOUR BEST", "30000 DUST FROM NEXT UPGRADE", "1 CARD FROM RAILGUN" };
        var corners = new Vector3[4];
        System.Func<RectTransform, RectTransform, Rect> rect = (rt, space) =>
        {
            rt.GetWorldCorners(corners);
            Vector3 a = space.InverseTransformPoint(corners[0]), c = space.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(a.x, a.y, c.x, c.y);
        };
        foreach (var line in lines)
        {
            view = build(line);
            view.Skip();
            Canvas.ForceUpdateCanvases();
            var t = view.SoCloseText;
            Check("\"" + line + "\" is on the panel, on the BREAKDOWN card", t != null && t.text == line && t.transform.parent.name == "Card1");
            if (t == null) continue;
            var card = (RectTransform)t.transform.parent;
            var title = card.Find("Label").GetComponent<Text>();
            Rect box = rect(t.rectTransform, card), titleBox = rect(title.rectTransform, card);
            float drawnLeft = box.xMax - t.preferredWidth;
            float titleRight = titleBox.xMin + title.preferredWidth;
            bool clearRows = true;
            for (int i = 0; i < DeathPanelView.BreakdownLabels.Length; i++)
            {
                var row = card.Find("Row" + i) as RectTransform;
                if (row != null && rect(row, card).Overlaps(box)) clearRows = false;
            }
            Check("... right of the title with room to spare (" + titleRight.ToString("0") + " < " + drawnLeft.ToString("0") + "), inside the card, over no row, at size " + t.fontSize,
                  drawnLeft >= titleRight + DeathPanelView.SoCloseGap - .5f && box.xMax <= card.rect.xMax && box.yMax <= card.rect.yMax && box.yMin >= card.rect.yMin && clearRows &&
                  t.fontSize >= DeathPanelView.SoCloseMinFontSize && t.fontSize <= DeathPanelView.SoCloseFontSize && !t.raycastTarget);
            Check("... its right edge is the points column's", Mathf.Abs(box.xMax - rect(card.Find("Row0/Points") as RectTransform, card).xMax) < 1f);
        }
        view = build("THIS LINE IS FAR TOO LONG TO EVER FIT ON THE TITLE ROW OF THE CARD");
        view.Skip();
        Check("a line that could not fit is not shown cut off: it is left out", view.SoCloseText == null);
        // the two things that can sit over the results draw on their own layers, above the panel
        Check("YOU CHOOSE NOW and the REVIVE card are their own overlays, not rows of the panel (they cannot push or cover the line's layout)",
              UpgradeChoicePopup.SortingOrder > 0 && TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/UI/DeathPanelView.cs")).IndexOf("ReviveOfferCard") < 0);
    }
}
