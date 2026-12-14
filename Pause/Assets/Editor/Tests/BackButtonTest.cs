using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// One BACK, everywhere (BackButton; user, 2026-12-01: "in every page the back button is in a different spot and also
// looks different"). Every page with a back control, staged by the screen-fit rig on phones, tall phones, tablets and the
// 2560x1600 desktop window:
//   * its back control is a BackButton (no other BACK), drawn in the game's themed button look (ThemedButton: the
//     cut-corner dp_button plate in the bone accent, bold bone label with an ink stroke), as is a popup's corner X
//   * it sits on the same pixels on every page of a device (within 1 px), at the safe area's top-left corner
//   * it is a full finger target (44 pt / 48 dp)
//   * nothing of the page sits under it (no tap target, no text: the rig's BACK / BACKBAND checks)
//   * a press does exactly what Android Back / Escape does on that page (same outcome, staged twice), with the shared
//     click / haptic feedback event
public static class BackButtonTest
{
    static int fails;

    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[BACKBTN] PASS  " : "[BACKBTN] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    // Every page with a back control (ScreenFitScreens ids).
    public static readonly string[] Pages =
    {
        "codex-grid", "codex-detail", "codex-music", "codex-world-detail", "codex-backdrops",
        "shop", "options-player", "leaderboard", "leaderboard-settings", "credits", "dock", "dock-popup-owned",
    };
    // The backdrop viewer costs as much as every other page together: full lane only.
    const string ViewerPage = "codex-backdrop-viewer";

    static readonly string[] GateDevices = { "iphone-15", "and-1080x2340-notch", "tab-1600x2560", "desk-2560x1600" };
    static readonly string[] FullDevices =
    {
        "iphone-15", "iphone-se", "iphone-16pm", "and-480x854", "and-1080x2340-notch", "and-1080x2400-corner",
        "flip7-1080x2520", "flip7-cover-948x1048", "fold-1812x2176", "tab-1600x2560", "ipad-pro", "desk-2560x1600",
    };

    public static int Execute()
    {
        fails = 0;
        try
        {
            Placement();
            Routing();
        }
        finally
        {
            ScreenFitRunner.Inspect = null;
            BackNavigator.ResetHooks();
            BackNavigator.Disarm();
        }
        Debug.Log("[BACKBTN] failures: " + fails);
        return fails;
    }

    // ---- where and how it looks ----

    static void Placement()
    {
        var devices = TestHarness.FullLane ? FullDevices : GateDevices;
        var pages = new List<string>(Pages);
        if (TestHarness.FullLane) pages.Add(ViewerPage);
        foreach (var id in devices)
        {
            var d = FitDevice.Find(id);
            if (d == null) { Check(id + ": device exists", false); continue; }
            Rect? first = null;
            string firstPage = null;
            foreach (var page in pages)
            {
                var screen = ScreenFitScreens.Find(page);
                if (screen == null) { Check(page + ": screen exists", false); continue; }
                var found = new List<ScreenFitRig.Back>();
                Rect want = default(Rect);
                float minTap = 0f;
                int otherBacks = 0;
                bool themed = true, closeThemed = true;
                ScreenFitRunner.Inspect = (rig, s) =>
                {
                    found.AddRange(rig.backs);
                    foreach (var b in rig.backs) themed &= Themed(b.button);
                    closeThemed = CloseThemed();
                    want = BackButton.PixelRect();
                    minTap = rig.device.MinTapPx;
                    otherBacks = OtherBacks(rig);
                };
                ScreenFitRunner.Shot shot;
                using (new TestHarness.Sandbox()) shot = ScreenFitRunner.Run(screen, d, null, 0);
                ScreenFitRunner.Inspect = null;
                string tag = page + " @ " + id + ": ";
                Check(tag + "staged (" + shot.error + ")", string.IsNullOrEmpty(shot.error));
                Check(tag + "shows the shared BackButton", found.Count > 0);
                Check(tag + "and no other BACK control (" + otherBacks + ")", otherBacks == 0);
                Check(tag + "drawn as the game's themed buttons (dp_button plate, bone accent, bold bone label, ink stroke)", themed);
                Check(tag + "a popup's corner X is drawn the same way", closeThemed);
                bool backFindings = false;
                foreach (var f in shot.findings)
                    if (!f.waived && (f.kind == "BACK" || f.kind == "BACKBAND"))
                    {
                        backFindings = true;
                        Debug.Log("[BACKBTN]   " + f.kind + " " + f.element + ": " + f.detail);
                    }
                Check(tag + "on its spot, finger-sized, nothing of the page under it", !backFindings);
                if (found.Count == 0) continue;
                Rect r = found[found.Count - 1].rect;
                Check(tag + "at the safe area's top-left (" + Describe(r) + " want " + Describe(want) + ")", Near(r, want, ScreenFitRig.BackTolerancePx));
                Check(tag + "a full finger target (" + r.width.ToString("F0") + "x" + r.height.ToString("F0") + " >= " + minTap.ToString("F0") + " px)",
                      r.width >= minTap - .5f && r.height >= minTap - .5f);
                if (first == null) { first = r; firstPage = page; }
                else Check(tag + "the very same pixels as on " + firstPage + " (within 1 px)", Near(r, first.Value, 1f));
            }
        }
    }

    // The BACK wears ThemedButton's look: the dp_button plate tinted bone, BOLD BONE label with an ink stroke.
    static bool Themed(BackButton b)
    {
        return b != null && b.Label != null && b.Label.text == BackButton.Caption &&
               ThemedButton.IsThemed(b.Plate, b.Label) && b.Plate.color == ThemedButton.Neutral;
    }

    // Every open dock card's corner X (BackButton.StyleClose) wears the same look.
    static bool CloseThemed()
    {
        foreach (var p in UnityEngine.Object.FindObjectsByType<DockPopup>(FindObjectsSortMode.None))
        {
            if (p.CloseButton == null || !p.CloseButton.gameObject.activeInHierarchy) continue;
            var rt = p.CloseButton.transform;
            var plate = rt.Find("Plate") != null ? rt.Find("Plate").GetComponent<Image>() : null;
            var x = rt.Find("X") != null ? rt.Find("X").GetComponent<Text>() : null;
            if (!ThemedButton.IsThemed(plate, x) || plate.color != ThemedButton.Neutral) return false;
        }
        return true;
    }

    // A button that reads BACK / CLOSE and is not the shared one.
    static int OtherBacks(ScreenFitRig rig)
    {
        int n = 0;
        foreach (var b in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
        {
            if (!b.IsActive() || b.GetComponent<BackButton>() != null) continue;
            bool counted = false;
            foreach (var t in b.GetComponentsInChildren<Text>())
            {
                string s = t.text != null ? t.text.Trim().ToUpperInvariant() : "";
                if (s == "BACK" || s == "CLOSE") { counted = true; break; }
            }
            if (counted && rig.taps.Exists(tp => tp.t == b.transform)) n++;
        }
        return n;
    }

    // ---- what it does: exactly Android Back / Escape ----

    static readonly List<string> loads = new List<string>();
    static int escapeFrame = -900000;

    static void Routing()
    {
        BackNavigator.LoadScene = s => loads.Add(s);
        BackNavigator.QuitApplication = () => loads.Add("<quit>");
        BackNavigator.Platform = () => RuntimePlatform.Android;
        var d = FitDevice.Find("iphone-15");
        foreach (var page in Pages)
        {
            var screen = ScreenFitScreens.Find(page);
            if (screen == null) continue;
            string before = null, byButton = null, byEscape = null;
            bool wired = false, feedback = false;
            int presses = 0;
            Action onPress = () => presses++;
            BackButton.Pressed += onPress;
            try
            {
                ScreenFitRunner.Inspect = (rig, s) =>
                {
                    var back = Top(rig);
                    if (back == null) return;
                    wired = back.RoutesToNavigator && back.Button.onClick.GetPersistentEventCount() == 0;
                    loads.Clear();
                    before = State();
                    int was = presses;
                    back.Button.onClick.Invoke();
                    feedback = presses == was + 1;
                    byButton = State();
                };
                using (new TestHarness.Sandbox()) ScreenFitRunner.Run(screen, d, null, 0);
                ScreenFitRunner.Inspect = (rig, s) =>
                {
                    loads.Clear();
                    BackNavigator.HandleEscape(escapeFrame--);
                    byEscape = State();
                };
                using (new TestHarness.Sandbox()) ScreenFitRunner.Run(screen, d, null, 0);
            }
            finally
            {
                ScreenFitRunner.Inspect = null;
                BackButton.Pressed -= onPress;
                BackNavigator.Disarm();
            }
            Check(page + ": BACK presses BackNavigator.Back, nothing wired in the scene beside it", wired);
            Check(page + ": a press gives the shared feedback (click + haptic)", feedback);
            Check(page + ": a press goes back one level (" + before + " -> " + byButton + ")", byButton != null && byButton != before);
            Check(page + ": Android Back / Escape does exactly the same (" + byEscape + ")", byEscape == byButton);
        }
    }

    // The topmost page's BACK (a modal's over its page's: the newest).
    static BackButton Top(ScreenFitRig rig)
    {
        BackButton top = null;
        int order = int.MinValue;
        foreach (var b in rig.backs)
        {
            var c = b.button.GetComponentInParent<Canvas>();
            int o = c != null ? c.rootCanvas.sortingOrder : 0;
            if (o >= order) { order = o; top = b.button; }
        }
        return top;
    }

    // What a back press can change, as one string.
    static string State()
    {
        var codex = CodexPanel.Current;
        var dock = SpaceDock.Instance;
        return "layers " + BackNavigator.LayerCount +
               " top " + (BackNavigator.Top != null ? BackNavigator.Top.GetType().Name : "-") +
               " loads [" + string.Join(",", loads) + "]" +
               " codex " + (codex != null ? (codex.IsOpen ? "open" : "shut") + (codex.InDetail ? "/detail" : "") + (codex.BackdropsOpen ? "/backdrops" : "") : "-") +
               " viewer " + CodexBackdropViewer.IsOpen +
               " shop " + ShopPanel.IsOpen +
               " board " + LeaderboardPanel.IsOpen +
               " settings " + (LeaderboardSettingsPanel.Current != null) +
               " dock " + (dock != null ? dock.Selected.ToString() + (dock.popup != null && dock.popup.Visible ? "/card" : "") : "-");
    }

    static bool Near(Rect a, Rect b, float tol)
    {
        return Mathf.Abs(a.xMin - b.xMin) <= tol && Mathf.Abs(a.xMax - b.xMax) <= tol &&
               Mathf.Abs(a.yMin - b.yMin) <= tol && Mathf.Abs(a.yMax - b.yMax) <= tol;
    }

    static string Describe(Rect r)
    {
        return "[" + r.xMin.ToString("F0") + ".." + r.xMax.ToString("F0") + " x " + r.yMin.ToString("F0") + ".." + r.yMax.ToString("F0") + "]";
    }
}
