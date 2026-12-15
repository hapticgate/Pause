using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// The credits are the HapticGate lockup, then Sina Serati, plus a Special thanks list (Josh Morris,
// Pouya Vafaee, Preston Nalls, Cody Everett). Guards against the old role lines and the Kenney
// attribution (CC0, not legally required; licence files stay in docs/licenses/)
// coming back, and checks the scroll still fits its text box (no truncation).
public static class CreditsTest
{
    static int failures;

    static void Check(string label, bool condition)
    {
        if (!condition) failures++;
        Debug.Log("[CR] " + (condition ? "PASS " : "FAIL ") + label);
    }

    public static void Run()
    {
        TestHarness.Exit(Execute());
    }

    public static int Execute()
    {
        failures = 0;
        using var sandbox = new TestHarness.Sandbox();

        EditorSceneManager.OpenScene("Assets/Scenes/creditsS7.unity", OpenSceneMode.Single);
        var mover = Object.FindFirstObjectByType<CreditsMove>();
        var text = mover != null ? mover.GetComponent<Text>() : null;
        Check("scrolling credits text exists", text != null);
        if (text == null) return failures;

        Check("the roll's text takes no raycasts (it must not block BACK)", !text.raycastTarget);
        var backButton = mover.transform.parent != null ? mover.transform.parent.GetComponentInChildren<Button>(true) : null;
        Check("BACK button exists", backButton != null);
        if (backButton != null)
        {
            mover.KeepControlsReachable();
            Transform t = backButton.transform;
            while (t.parent != mover.transform.parent) t = t.parent;
            Check("BACK is drawn above the roll", t.GetSiblingIndex() > mover.transform.GetSiblingIndex());
        }

        string credits = text.text;
        foreach (string banned in new[] { "Phaser", "Mastermind", "Master Mind", "Creative director", "Beta",
                                          "Developed By", "Audio Engineer", "Kenney", "CC0", "Particles and sprites" })
            Check("credits do not mention '" + banned + "'",
                  credits.IndexOf(banned, System.StringComparison.OrdinalIgnoreCase) < 0);

        Check("the roll opens with the name under the lockup (no 'Made by' line: the lockup says HapticGate)",
              credits.StartsWith("Sina Serati") && credits.IndexOf("Made by") < 0);
        Check("HapticGate name art is installed (head of the roll)", HapticGateMark.Wordmark() != null);
        Check("Sina Serati is credited once",
              credits.IndexOf("Sina Serati") >= 0 &&
              credits.IndexOf("Sina Serati") == credits.LastIndexOf("Sina Serati"));
        var shah = System.Text.RegularExpressions.Regex.Match(credits, @"(?m)^[ \t]*Shah[ \t]*\r?$");
        Check("Special thanks section lists everyone",
              credits.Contains("Special thanks") && credits.IndexOf("Special thanks") > credits.IndexOf("Sina Serati") &&
              credits.Contains("Josh Morris") && credits.Contains("Pouya Vafaee") && credits.Contains("Preston Nalls") &&
              credits.Contains("Cody Everett") && credits.IndexOf("Cody Everett") > credits.IndexOf("Special thanks") &&
              shah.Success && shah.Index > credits.IndexOf("Special thanks"));
        Check("Shah is credited once", System.Text.RegularExpressions.Regex.Matches(credits, @"(?m)^[ \t]*Shah[ \t]*\r?$").Count == 1);
        Check("Cody Everett is credited once", credits.IndexOf("Cody Everett") == credits.LastIndexOf("Cody Everett"));
        Check("no iOS/Android duplicate lines", !credits.Contains("iOS Developer") && !credits.Contains("Android Developer"));
        Check("closing line is spelled right", credits.Contains("Thank you for playing.") && !credits.Contains("playting"));
        Check("no runs of 5+ blank lines", !credits.Contains("\n\n\n\n\n\n"));

        MarkLockup(mover, text);

        // The text box truncates overflow, so the whole roll must fit in it.
        var rt = text.rectTransform;
        var settings = text.GetGenerationSettings(rt.rect.size);
        float needed = text.cachedTextGeneratorForLayout.GetPreferredHeight(credits, settings) / text.pixelsPerUnit;
        Check("credits fit their text box (" + needed + " <= " + rt.rect.height + ")", needed <= rt.rect.height);

        return failures;
    }

    // The HapticGate logo at the head of the roll is the brand's mark over HAPTICGATE (HapticGateLockup): seven bars
    // in the red set at the brand's offsets, rippling on arrival and softly after; the roll is on screen at once and
    // starts rising within half a second.
    static void MarkLockup(CreditsMove mover, Text text)
    {
        Check("no lead-in before the roll moves (" + CreditsMove.LeadIn + " s)", CreditsMove.LeadIn <= 0.05f);
        Check("roll is moving within 0.5 s", CreditsMove.ScrollDistance(0f) == 0f &&
              CreditsMove.ScrollDistance(0.3f) > 0f && CreditsMove.ScrollDistance(0.5f) > 3f);
        Check("scroll distance never goes backwards",
              CreditsMove.ScrollDistance(0.39f) <= CreditsMove.ScrollDistance(0.41f) &&
              CreditsMove.ScrollDistance(2f) < CreditsMove.ScrollDistance(3f));

        mover.EnsureLockup();
        var lockup = mover.transform.Find(CreditsMove.LockupName) as RectTransform;
        var mark = lockup != null ? lockup.GetComponent<HapticGateLockup>() : null;
        Check("credits logo is the HapticGate lockup (the mark over HAPTICGATE)", mark != null && mover.Lockup == mark && mark.Word != null && mark.Word.sprite == HapticGateMark.Wordmark());
        if (mark == null) return;
        bool geometry = true, colours = true;
        float unit = mark.Unit;
        for (int k = 0; k < HapticGateMark.Bars; k++)
        {
            var bar = mark.Bar(k).rectTransform;
            Vector2 c = HapticGateMark.BarCentre(k);
            geometry &= Mathf.Abs(bar.sizeDelta.x - HapticGateMark.BarW * unit) < .01f && Mathf.Abs(bar.sizeDelta.y - HapticGateMark.BarH * unit) < .01f &&
                        Mathf.Abs(bar.anchoredPosition.x - c.x * unit) < .01f;
            colours &= mark.Bar(k).color == (Color)HapticGateMark.Red[k];
        }
        Check("the mark is the brand's: seven 81 x 9 bars at their offsets, at rest when the screen opens", geometry && mark.Taps == 0);
        Check("... in Pause's red set", colours);
        Check("the name sits under the mark, the lockup's width", mark.Word.rectTransform.sizeDelta.x == lockup.rect.width &&
              mark.Word.rectTransform.anchoredPosition.y + mark.Word.rectTransform.sizeDelta.y < lockup.rect.height - HapticGateMark.Box * unit);

        // On a 9:16 phone (SafeAreaClamp's 800x1422 reference) the logo and the first line are on screen at t = 0.
        var trt = text.rectTransform;
        float half = SafeAreaClamp.PortraitReference.y * 0.5f;
        float textTop = trt.anchoredPosition.y + trt.rect.height * (1f - trt.pivot.y);
        float logoTop = textTop + lockup.anchoredPosition.y + lockup.rect.height;
        Check("first credit line visible at once (top " + textTop + " within +/-" + half + ")", textTop < half && textTop > -half + 100f);
        Check("logo fully on screen at once (top " + logoTop + " < " + half + ")", logoTop < half);

        Vector2 at0 = trt.anchoredPosition;
        for (int i = 0; i < 18; i++) mover.Step(1f / 60f);   // 0.3 s
        Check("roll has started rising at 0.3 s", trt.anchoredPosition.y > at0.y);
        float swing = 0f;
        for (int i = 0; i < 24; i++) { mover.Step(1f / 60f); swing = Mathf.Max(swing, Mathf.Abs(mark.Offset(3))); }   // 0.7 s
        Check("the mark ripples as it arrives (the middle bar swings " + swing.ToString("F2") + " units, never past 9)", mark.Taps == 1 && swing > 3f && swing <= 9f);
        for (int i = 0; i < 258; i++) mover.Step(1f / 60f);  // 5 s
        bool rest = true;
        for (int k = 0; k < HapticGateMark.Bars; k++) rest &= Mathf.Abs(mark.Offset(k)) < 2f;
        Check("... and softly again every 4 s (" + mark.Taps + " ripples by 5 s)", mark.Taps == 2 && rest);
        Check("logo still on screen at 5 s while it plays out", textTop + (trt.anchoredPosition.y - at0.y) + lockup.anchoredPosition.y + lockup.rect.height * 0.5f < half);
        trt.anchoredPosition = at0;
        Bounce(mover, trt);
    }

    // The roll rises to the top of the screen, turns round, then drifts and bounces off
    // every edge at the same speed without ever leaving the visible area.
    static void Bounce(CreditsMove mover, RectTransform trt)
    {
        mover.Seed(7);
        Vector2 lo, hi;
        mover.GetLimits(out lo, out hi);
        bool inside = true, speedHeld = true, sawDown = false, sawLeft = false, sawRight = false, sawUp = false;
        bool risingBeforeHit = true;
        const float eps = 0.01f;
        for (int i = 0; i < 60 * 600; i++)
        {
            float before = trt.anchoredPosition.y;
            mover.Step(1f / 60f);
            Vector2 p = trt.anchoredPosition;
            if (!mover.Drifting && p.y < before) risingBeforeHit = false;
            if (p.x < lo.x - eps || p.x > hi.x + eps || p.y < lo.y - eps || p.y > hi.y + eps) inside = false;
            if (mover.Drifting)
            {
                if (Mathf.Abs(mover.Velocity.magnitude - CreditsMove.Speed) > 0.1f) speedHeld = false;
                if (mover.Velocity.y < 0f) sawDown = true; else sawUp = true;
                if (mover.Velocity.x < 0f) sawLeft = true; else if (mover.Velocity.x > 0f) sawRight = true;
            }
        }
        Check("roll only rises until it meets the top of the screen", risingBeforeHit);
        Check("roll turns round at the top and drifts", mover.Drifting && sawDown && sawUp);
        Check("drift keeps the speed after every bounce", speedHeld);
        Check("block stays inside the screen for 10 minutes of drift", inside);
        Check("drift wanders both ways sideways", sawLeft && sawRight);
    }
}
