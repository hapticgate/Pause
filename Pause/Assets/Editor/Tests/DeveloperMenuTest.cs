using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Options > DEVELOPER MENU (DeveloperOptions) and the Developer menu it opens (DeveloperMenuPanel):
//
//   1  a build without developer mode (DeveloperUnlocks.Available false): no developer row in Options, the menu and the
//      flags page refuse to open, no developer control exists anywhere -- even with the mode's pref left on
//   2  a developer build: DEVELOPER OFF shows, DEVELOPER MENU only while the mode is on; a tap opens the menu
//   3  the menu holds every developer control (RUN / ECONOMY / ADS & UPDATES / FEATURE FLAGS), each still works
//      through its button: the start-world picker, BOSS RUSH, DESCENT RUSH (one rush at a time), +1000 STARDUST, the
//      two-tap WIPE, UPDATE CHECK, AD TEST SUITE (status labels fall back), FEATURE FLAGS. FUSION TEST and SIMULATE
//      SEASON 2 are gone (1.3.0 trim)
//   4  BACK (and Android back: BackNavigator) closes the flags page first, then the menu, back to Options; the mode
//      switched off closes the menu, and a control tapped after that does nothing
//   5  it fits small phones (720x1280 and the screen-fit set): every control a real touch target inside the safe
//      area and the panel, no two overlapping, all type 16 units or more, the list scrolls to its last control
//   6  (PAUSE_DEVMENU_SHEET=<png path>) one still sheet at 720x1280: Options (mode on), the menu's top, the menu scrolled
public static class DeveloperMenuTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DEVMENU] PASS  " : "[DEVMENU] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    // Every control the menu must hold (one per developer feature that used to sit in Options).
    static readonly string[] Expected =
    {
        "PrevWorld", "WorldName", "NextWorld", "DeveloperBossRush", "DeveloperDescentRush",
        "DeveloperAddDust", "DeveloperWipeDust", "DeveloperUpdateCheck", "DeveloperAdTestSuite",
        "DeveloperFeatureFlags",
    };

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        PlayerPrefs.SetString("HasDoneTut", "true");
        try
        {
            NotAvailable();
            OptionsRows();
            Controls();
            BackAndOff();
            Fits();
            string sheet = System.Environment.GetEnvironmentVariable("PAUSE_DEVMENU_SHEET");
            if (!string.IsNullOrEmpty(sheet)) StillSheet(sheet);
        }
        finally
        {
            DeveloperMenuPanel.Close();
            FeatureFlagsPanel.Close();
            DeveloperUnlocks.TestAvailableOverride = null;
            BossDev.SetRushMode(0);
            DescentDev.SetRushMode(0);
            FusionTestMode.Reset();
            ForceUpdate.SetDebugOverride(null);
            AdManager.Reset();
            BackNavigator.ResetHooks();
            Time.timeScale = 1f;
        }
        Debug.Log("[DEVMENU] failures: " + fails);
        return fails;
    }

    static Font Orbitron() { return AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/Orbitron/Orbitron-Bold.ttf"); }

    static DeveloperOptions OpenOptions()
    {
        EditorSceneLoader.Open("leaderboardS3");
        var dev = new GameObject("~DeveloperOptions").AddComponent<DeveloperOptions>();
        dev.SendMessage("Start");
        return dev;
    }

    static void Tap(GameObject go) { if (go != null) go.GetComponent<Button>().onClick.Invoke(); }
    static string LabelOf(GameObject go) { var t = go != null ? go.GetComponentInChildren<Text>(true) : null; return t != null ? t.text : "(missing)"; }

    static int StrayControls()
    {
        int n = 0;
        foreach (var name in Expected) if (SceneUtil.FindAny(name) != null) n++;
        return n;
    }

    // ---- 1 ----
    static void NotAvailable()
    {
        DeveloperUnlocks.TestAvailableOverride = false;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);   // a leftover pref must not unlock anything
        OpenOptions();
        Check("not Available: developer mode reads off even with its pref on", !DeveloperUnlocks.Enabled);
        Check("not Available: no DEVELOPER switch, no DEVELOPER MENU row in Options",
              SceneUtil.FindAny(DeveloperOptions.ToggleRowName) == null && SceneUtil.FindAny(DeveloperOptions.MenuRowName) == null);
        Check("not Available: the Developer menu refuses to open", DeveloperMenuPanel.Open(Orbitron(), new Vector2(720, 1280), new Rect(0, 0, 720, 1280)) == null && !DeveloperMenuPanel.IsOpen);
        Check("not Available: the FEATURE FLAGS page refuses to open", FeatureFlagsPanel.Open(Orbitron(), new Vector2(720, 1280), new Rect(0, 0, 720, 1280)) == null);
        Check("not Available: no developer control exists anywhere (" + StrayControls() + ")", StrayControls() == 0);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        DeveloperUnlocks.TestAvailableOverride = null;
    }

    // ---- 2 ----
    static void OptionsRows()
    {
        DeveloperUnlocks.TestAvailableOverride = true;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        OpenOptions();
        var toggle = SceneUtil.FindAny(DeveloperOptions.ToggleRowName);
        var menuRow = SceneUtil.FindAny(DeveloperOptions.MenuRowName);
        Check("developer build, mode off: DEVELOPER OFF shows", toggle != null && toggle.activeSelf && LabelOf(toggle) == "DEVELOPER  OFF");
        Check("... with the Options ON/OFF switch, off", OptionsSwitch.Find(toggle) != null && !OptionsSwitch.Find(toggle).On);
        Check("... the DEVELOPER MENU row is hidden", menuRow != null && !menuRow.activeSelf);
        Check("... no developer control in Options (" + StrayControls() + ")", StrayControls() == 0);
        Check("... the menu refuses to open while the mode is off", DeveloperMenuPanel.Open() == null);
        Tap(toggle);
        Check("a tap: DEVELOPER ON, the switch on", DeveloperUnlocks.Enabled && LabelOf(toggle) == "DEVELOPER  ON" && OptionsSwitch.Find(toggle).On);
        Check("... the DEVELOPER MENU row shows, amber, above the switch",
              menuRow.activeSelf && LabelOf(menuRow) == DeveloperOptions.MenuCaption && menuRow.GetComponentInChildren<Text>(true).color == AkiraPalette.Amber &&
              ((RectTransform)menuRow.transform).anchoredPosition.y > ((RectTransform)toggle.transform).anchoredPosition.y);
        Check("... still the only developer rows in Options (" + StrayControls() + ")", StrayControls() == 0);
        Tap(menuRow);
        Check("DEVELOPER MENU opens the Developer menu", DeveloperMenuPanel.IsOpen);
        DeveloperMenuPanel.Close();
        Tap(toggle);
        Check("DEVELOPER OFF again: the menu row hides", !DeveloperUnlocks.Enabled && !menuRow.activeSelf);
    }

    // ---- 3 ----
    static DeveloperMenuPanel OpenMenu()
    {
        if (!DeveloperUnlocks.Enabled) DeveloperUnlocks.SetEnabledByUser(true);
        var panel = DeveloperMenuPanel.Open(Orbitron(), new Vector2(720, 1280), new Rect(0, 0, 720, 1280));
        return panel;
    }

    static void Controls()
    {
        DeveloperUnlocks.TestAvailableOverride = true;
        OpenOptions();
        var panel = OpenMenu();
        Check("the menu opens in developer mode", panel != null);
        if (panel == null) return;

        int missing = 0;
        foreach (var name in Expected)
        {
            Button b;
            if (!panel.Controls.TryGetValue(name, out b) || b == null || !b.gameObject.activeInHierarchy) { missing++; Check("control " + name + " is in the menu", false); }
        }
        Check("the menu holds every developer control (" + (Expected.Length - missing) + " / " + Expected.Length + ")", missing == 0 &&
              panel.Controls.Count == Expected.Length && DeveloperMenuPanel.ControlNames.Length == Expected.Length);
        var headings = new List<string>();
        foreach (var t in panel.GetComponentsInChildren<Text>(true))
            if (t.transform.name.StartsWith("Section_")) headings.Add(t.text);
        Check("sections RUN, ECONOMY, ADS & UPDATES, FEATURE FLAGS in that order (" + string.Join(", ", headings) + ")",
              string.Join("|", headings) == string.Join("|", DeveloperMenuPanel.Sections) && headings.Count == 4);
        Check("FUSION TEST and SIMULATE SEASON 2 are gone", !panel.Controls.ContainsKey("DeveloperFusionTest") && !panel.Controls.ContainsKey("DeveloperSeason2"));
        System.Func<string, string> L = n => panel.LabelOf(n);
        System.Func<string, Button> B = n => panel.Controls[n];

        // RUN: the start-world picker
        int count = WorldManager.Worlds.Length;
        DeveloperUnlocks.SelectWorld(0);
        panel.Refresh();
        string Name(int i) { return "START  " + WorldManager.Worlds[i].displayName.ToUpperInvariant(); }
        Check("START reads the pick (" + L("WorldName") + ")", L("WorldName") == Name(0));
        B("NextWorld").onClick.Invoke();
        Check("> steps forward, saved (" + L("WorldName") + ")", DeveloperUnlocks.SelectedWorld == 1 && L("WorldName") == Name(1) &&
              PlayerPrefs.GetInt(DeveloperUnlocks.SelectedWorldKey, -1) == 1);
        B("PrevWorld").onClick.Invoke();
        B("PrevWorld").onClick.Invoke();
        Check("< steps back and wraps (" + L("WorldName") + ")", DeveloperUnlocks.SelectedWorld == count - 1 && L("WorldName") == Name(count - 1));
        B("WorldName").onClick.Invoke();
        Check("the name steps forward too", DeveloperUnlocks.SelectedWorld == 0 && L("WorldName") == Name(0));

        // RUN: the rush switches (one at a time)
        BossDev.SetRushMode(0);
        DescentDev.SetRushMode(0);
        panel.Refresh();
        bool boss = true, descent = true;
        for (int i = 1; i <= 3; i++)
        {
            B("DeveloperBossRush").onClick.Invoke();
            boss &= BossDev.RushMode == i % 3 && L("DeveloperBossRush") == BossDev.RushLabel(i % 3);
        }
        for (int i = 1; i <= 3; i++)
        {
            B("DeveloperDescentRush").onClick.Invoke();
            descent &= DescentDev.RushMode == i % 3 && L("DeveloperDescentRush") == DescentDev.RushLabel(i % 3);
        }
        Check("BOSS RUSH cycles OFF > ON > FINAL > OFF, its label with it", boss);
        Check("DESCENT RUSH cycles OFF > ON > LOOP > OFF, its label with it", descent);
        B("DeveloperBossRush").onClick.Invoke();
        B("DeveloperDescentRush").onClick.Invoke();
        bool descentWon = DescentDev.RushMode == DescentDev.RushOn && BossDev.RushMode == BossDev.RushOff &&
                          L("DeveloperBossRush") == BossDev.RushLabel(BossDev.RushOff);
        B("DeveloperBossRush").onClick.Invoke();
        bool bossWon = BossDev.RushMode == BossDev.RushOn && DescentDev.RushMode == DescentDev.RushOff &&
                       L("DeveloperDescentRush") == DescentDev.RushLabel(DescentDev.RushOff);
        Check("one rush at a time: DESCENT RUSH on turns BOSS RUSH off and back, both labels with it", descentWon && bossWon);
        BossDev.SetRushMode(0);
        DescentDev.SetRushMode(0);
        panel.Refresh();

        // ECONOMY
        float now = Time.unscaledTime;
        float dust = StarDustLedger.Saved;
        B("DeveloperAddDust").onClick.Invoke();
        Check("+1000 STARDUST adds exactly 1000 and says the balance (" + L("DeveloperAddDust") + ")",
              Mathf.Approximately(StarDustLedger.Saved, dust + 1000f) && L("DeveloperAddDust") == "+1000  =  " + Mathf.FloorToInt(dust + 1000f).ToString("N0"));
        panel.Tick(now + DeveloperMenuPanel.FeedbackSeconds + 1f);
        Check("... the label falls back to +1000 STARDUST", L("DeveloperAddDust") == DeveloperMenuPanel.AddDustCaption);
        B("DeveloperWipeDust").onClick.Invoke();
        Check("WIPE: one tap only arms it (" + L("DeveloperWipeDust") + "), nothing wiped",
              L("DeveloperWipeDust") == DeveloperMenuPanel.WipeArmedCaption && StarDustLedger.Saved > 0f);
        panel.Tick(Time.unscaledTime + DeveloperDustTools.ConfirmSeconds + 1f);
        Check("... unconfirmed, it disarms", L("DeveloperWipeDust") == DeveloperMenuPanel.WipeCaption);
        B("DeveloperWipeDust").onClick.Invoke();
        B("DeveloperWipeDust").onClick.Invoke();
        Check("... two taps wipe (" + L("DeveloperWipeDust") + "), developer mode stays on",
              L("DeveloperWipeDust") == DeveloperMenuPanel.WipedCaption && DeveloperUnlocks.Enabled);
        panel.Tick(Time.unscaledTime + DeveloperMenuPanel.FeedbackSeconds + 1f);
        Check("... then reads WIPE DUST & COLLECTION again", L("DeveloperWipeDust") == DeveloperMenuPanel.WipeCaption);

        // ADS & UPDATES
        ForceUpdate.SetDebugOverride(null);
        panel.Refresh();
        bool update = true;
        var seen = new HashSet<string>();
        for (int i = 0; i < 3; i++)
        {
            var next = ForceUpdate.NextDebug(ForceUpdate.DebugOverride);
            B("DeveloperUpdateCheck").onClick.Invoke();
            update &= ForceUpdate.DebugOverride == next && L("DeveloperUpdateCheck") == ForceUpdate.DebugLabel(next);
            seen.Add(L("DeveloperUpdateCheck"));
        }
        Check("UPDATE CHECK cycles REAL > CHIP > CARD > REAL, saved and shown (" + string.Join(", ", seen) + ")",
              update && seen.Count == 3 && ForceUpdate.DebugOverride == null);
        AdManager.Reset();
        Check("AD TEST SUITE reads its caption", L("DeveloperAdTestSuite") == DeveloperMenuPanel.AdSuiteCaption);
        B("DeveloperAdTestSuite").onClick.Invoke();
        Check("... with no ad suite in the build it says NOT AVAILABLE", L("DeveloperAdTestSuite") == DeveloperMenuPanel.AdSuiteMissing);
        panel.Tick(Time.unscaledTime + DeveloperMenuPanel.FeedbackSeconds + 1f);
        Check("... and falls back", L("DeveloperAdTestSuite") == DeveloperMenuPanel.AdSuiteCaption);

        // FEATURE FLAGS
        B("DeveloperFeatureFlags").onClick.Invoke();
        Check("FEATURE FLAGS opens the flags page with its DEV ACTIONS, over the menu",
              FeatureFlagsPanel.IsOpen && FeatureFlagsPanel.Current.JumpButton != null && FeatureFlagsPanel.Current.PullButton != null &&
              FeatureFlagsPanel.Current.GetComponent<Canvas>().sortingOrder > panel.GetComponent<Canvas>().sortingOrder);
        FeatureFlagsPanel.Close();
        DeveloperMenuPanel.Close();
    }

    // ---- 4 ----
    static void BackAndOff()
    {
        DeveloperUnlocks.TestAvailableOverride = true;
        OpenOptions();
        var loads = new List<string>();
        BackNavigator.LoadScene = s => loads.Add(s);
        var panel = OpenMenu();
        Check("the menu has the shared BACK button", panel != null && panel.GetComponentInChildren<BackButton>(true) != null);
        panel.Controls[DeveloperMenuPanel.FeatureFlagsName].onClick.Invoke();
        BackNavigator.Back();
        Check("Back: the flags page closes first, the menu stays", !FeatureFlagsPanel.IsOpen && DeveloperMenuPanel.IsOpen);
        BackNavigator.Back();
        Check("Back again: the menu closes, Options stays (no scene change)", !DeveloperMenuPanel.IsOpen && loads.Count == 0 &&
              SceneUtil.FindAny(DeveloperOptions.MenuRowName) != null);
        var again = OpenMenu();
        var back = again != null ? again.GetComponentInChildren<BackButton>(true) : null;
        bool found = back != null, routes = found && back.RoutesToNavigator, opened = DeveloperMenuPanel.IsOpen;
        if (found) back.Button.onClick.Invoke();
        Check("the on-screen BACK closes the menu too (found " + found + ", routes to the navigator " + routes + ", was open " + opened +
              ", open now " + DeveloperMenuPanel.IsOpen + ", loads " + loads.Count + ")", found && routes && !DeveloperMenuPanel.IsOpen && loads.Count == 0);

        // developer mode switched off under an open menu: it closes, and a stale tap does nothing
        panel = OpenMenu();
        var add = panel.Controls[DeveloperMenuPanel.AddDustName];
        float dust = StarDustLedger.Saved;
        DeveloperUnlocks.SetEnabledByUser(false);
        add.onClick.Invoke();
        Check("mode off: a stale tap adds nothing and closes the menu", Mathf.Approximately(StarDustLedger.Saved, dust) && !DeveloperMenuPanel.IsOpen);
        panel = OpenMenu();
        DeveloperUnlocks.SetEnabledByUser(false);
        if (panel != null) panel.SendMessage("Update");
        Check("mode off: the open menu closes itself", !DeveloperMenuPanel.IsOpen);
        BackNavigator.ResetHooks();
    }

    // ---- 5 ----
    static readonly string[] FitDevices = { "and-720x1280", "and-480x854", "iphone-se", "flip7-cover-948x1048", "and-1080x2340-notch", "ipad-9" };

    static void Fits()
    {
        DeveloperUnlocks.TestAvailableOverride = true;
        foreach (var id in FitDevices)
        {
            var device = FitDevice.Find(id);
            if (device == null) { Check(id + ": device exists", false); continue; }
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects, UnityEditor.SceneManagement.NewSceneMode.Single);
            using (var rig = new ScreenFitRig(device, CameraFit.GameplayHalfWidth))
            {
                if (!DeveloperUnlocks.Enabled) DeveloperUnlocks.SetEnabledByUser(true);
                var panel = DeveloperMenuPanel.Open(Orbitron(), new Vector2(rig.W, rig.H), device.Safe, true);
                rig.Sync();
                if (panel == null) { Check(id + ": the menu opens", false); continue; }
                Measure(rig, panel, id + " (top)");
                if (panel.Scrolls)
                {
                    panel.Scroll.verticalNormalizedPosition = 0f;
                    Canvas.ForceUpdateCanvases();
                    rig.Sync();
                    Measure(rig, panel, id + " (scrolled to the end)");
                    var last = rig.PixelRect((RectTransform)panel.Controls[DeveloperMenuPanel.FeatureFlagsName].transform);
                    var vp = rig.PixelRect(panel.Viewport);
                    Check(id + ": scrolled to the end, the last control (FEATURE FLAGS) shows whole", last.yMin >= vp.yMin - 1f && last.yMax <= vp.yMax + 1f);
                }
                Check(id + ": on a short phone the list scrolls", device.h > 1300 || panel.Scrolls);
                Readable(rig, panel, id);
                DeveloperMenuPanel.Close();
            }
        }
    }

    // The controls that show (clipped to the viewport): finger-sized, inside the panel and the safe area, none overlapping.
    static void Measure(ScreenFitRig rig, DeveloperMenuPanel panel, string tag)
    {
        var vp = rig.PixelRect(panel.Viewport);
        var panelRect = rig.PixelRect(panel.PanelRoot);
        var safe = rig.device.Safe;
        var rects = new List<Rect>();
        var names = new List<string>();
        int small = 0, outside = 0, visible = 0;
        foreach (var kv in panel.Controls)
        {
            var full = rig.HitRect(kv.Value);
            var r = Rect.MinMaxRect(Mathf.Max(full.xMin, vp.xMin), Mathf.Max(full.yMin, vp.yMin), Mathf.Min(full.xMax, vp.xMax), Mathf.Min(full.yMax, vp.yMax));
            if (r.width < 1f || r.height < 1f) continue;
            visible++;
            bool whole = Mathf.Approximately(r.height, full.height);
            if (whole && (full.height < rig.device.MinTapPx - .5f || full.width < rig.device.MinTapPx - .5f)) { small++; Debug.Log("[DEVMENU] (small: " + kv.Key + " " + full + ")"); }
            if (r.xMin < panelRect.xMin - 1f || r.xMax > panelRect.xMax + 1f || r.xMin < safe.xMin - 1f || r.xMax > safe.xMax + 1f ||
                r.yMin < safe.yMin - 1f || r.yMax > safe.yMax + 1f) { outside++; Debug.Log("[DEVMENU] (outside: " + kv.Key + " " + r + ")"); }
            rects.Add(r); names.Add(kv.Key);
        }
        int overlaps = 0;
        for (int i = 0; i < rects.Count; i++)
            for (int j = i + 1; j < rects.Count; j++)
            {
                var a = rects[i]; var c = rects[j];
                if (Mathf.Min(a.xMax, c.xMax) - Mathf.Max(a.xMin, c.xMin) > 1f && Mathf.Min(a.yMax, c.yMax) - Mathf.Max(a.yMin, c.yMin) > 1f)
                { overlaps++; Debug.Log("[DEVMENU] (overlap: " + names[i] + " / " + names[j] + ")"); }
            }
        Check(tag + ": " + visible + " controls show, each at least 48 dp (" + small + " under)", visible > 0 && small == 0);
        Check(tag + ": all inside the panel and the safe area (" + outside + " outside)", outside == 0);
        Check(tag + ": no two overlap (" + overlaps + ")", overlaps == 0);
        Check(tag + ": the panel sits inside the safe area", panelRect.xMin >= safe.xMin - 1f && panelRect.xMax <= safe.xMax + 1f && panelRect.yMin >= safe.yMin - 1f && panelRect.yMax <= safe.yMax + 1f);
    }

    static void Readable(ScreenFitRig rig, DeveloperMenuPanel panel, string tag)
    {
        Rect panelRect = rig.PixelRect(panel.PanelRoot);
        int small = 0, cut = 0, outside = 0, n = 0;
        foreach (var t in panel.GetComponentsInChildren<Text>(true))
        {
            if (string.IsNullOrEmpty(t.text) || t.GetComponentInParent<BackButton>() != null) continue;
            OneSizeText.FitNow(t);
            Rect glyphs; float px; bool truncated;
            if (!rig.MeasureText(t, out glyphs, out px, out truncated)) continue;
            n++;
            if (t.fontSize < 16) { small++; Debug.Log("[DEVMENU] (small text: " + t.name + " '" + t.text + "' " + t.fontSize + ")"); }
            if (truncated) { cut++; Debug.Log("[DEVMENU] (cut: " + t.transform.parent.name + " '" + t.text + "')"); }
            if (glyphs.xMin < panelRect.xMin - 1f || glyphs.xMax > panelRect.xMax + 1f) { outside++; Debug.Log("[DEVMENU] (text outside: '" + t.text + "')"); }
        }
        Check(tag + ": " + n + " texts, all at 16 units or more (" + small + " under), none cut (" + cut + "), all inside the panel (" + outside + ")",
              n > 0 && small == 0 && cut == 0 && outside == 0);
    }

    // ---- 6 ----
    static void StillSheet(string path)
    {
        DeveloperUnlocks.TestAvailableOverride = true;
        if (!DeveloperUnlocks.Enabled) DeveloperUnlocks.SetEnabledByUser(true);
        var device = FitDevice.Find("and-720x1280");
        var frames = new List<Texture2D>();
        EditorSceneLoader.Open("leaderboardS3");
        Time.timeScale = 1f;
        var screen = ScreenFitScreens.Find("options");
        using (var rig = new ScreenFitRig(device, screen.MinHalfWidth))
        {
            MenuStyler.StyleScene();
            LeaderboardService.Instance = new LeaderboardService(new FakeLeaderboards(), () => 0f) { Ios = rig.device.ios };
            rig.Sync();
            Add<DeveloperOptions>("~DeveloperOptions");
            Add<RandomUpgradesOptions>("~RandomUpgradesOptions");
            Add<UpgradeQueueOptions>("~UpgradeQueueOptions");
            Add<VibrationOptions>("~VibrationOptions");
            Add<PerchOptions>("~PerchOptions");
            Add<UpgradeOfferOptions>("~UpgradeOfferOptions");
            Add<SoundOptions>("~SoundOptions");
            Add<UltimateOptions>("~UltimateOptions");
            Add<DamageNumbersOptions>("~DamageNumbersOptions");
            Add<LeaderboardSettingsOptions>("~LeaderboardSettingsOptions");
            SafeAreaClamp.AttachAll("leaderboardS3");
            rig.Sync();
            SafeAreaClamp.AttachAll("leaderboardS3");
            rig.Sync();
            frames.Add(rig.Capture(0, false));
            var panel = DeveloperMenuPanel.Open(Orbitron(), new Vector2(rig.W, rig.H), device.Safe, true);
            rig.Sync();
            foreach (float at in new[] { 1f, 0f })
            {
                panel.Scroll.verticalNormalizedPosition = at;
                Canvas.ForceUpdateCanvases();
                foreach (var t in panel.GetComponentsInChildren<Text>(true)) OneSizeText.FitNow(t);
                rig.Sync();
                frames.Add(rig.Capture(0, false));
            }
            DeveloperMenuPanel.Close();
        }
        int gap = 16, w = frames[0].width, h = frames[0].height;
        var sheet = new Texture2D(w * frames.Count + gap * (frames.Count + 1), h + 2 * gap, TextureFormat.RGB24, false);
        var bg = new Color32[sheet.width * sheet.height];
        for (int i = 0; i < bg.Length; i++) bg[i] = new Color32(24, 24, 28, 255);
        sheet.SetPixels32(bg);
        for (int i = 0; i < frames.Count; i++) sheet.SetPixels(gap + i * (w + gap), gap, w, h, frames[i].GetPixels());
        sheet.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, sheet.EncodeToPNG());
        Debug.Log("[DEVMENU] SHEET " + path + " (" + sheet.width + "x" + sheet.height + ")");
        foreach (var f in frames) Object.DestroyImmediate(f);
        Object.DestroyImmediate(sheet);
    }

    static T Add<T>(string name) where T : MonoBehaviour
    {
        var c = new GameObject(name).AddComponent<T>();
        c.SendMessage("Start");
        return c;
    }
}
