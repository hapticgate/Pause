using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// READABLE BUTTONS (e.g. watch replay in atlas log under log). The semantic-tag pass (TagPalette) swapped the atlas log's red selection for
// TagPalette.Info, the neon cyan meant for TYPE, and every filled chip under bone type became bone on cyan (~1.1:1).
//
//   * every shared filled-button style keeps its label >= 4.5:1 against its fill (WCAG AA for text);
//   * the atlas log, built for real (a world's INFO | BACKDROPS, LAST STAND with WATCH REPLAY, the tab row), draws no
//     cx_tab chip whose label is under 4.5:1 against it;
//   * no script fills a chip / frame / filled button with the neon cyan (AtlasLogUi.Select, TagPalette.Info,
//     AkiraPalette.Cyan) under bone type.
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod UiContrastTest.Run
public static class UiContrastTest
{
    public const float MinContrast = 4.5f;

    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[CONTRAST] PASS  " : "[CONTRAST] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        Styles();
        Sources();
        using (new TestHarness.Sandbox()) AtlasLogEntries();
        Debug.Log("[CONTRAST] " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
        return fails;
    }

    // WCAG 2 relative luminance / contrast ratio (opaque colours).
    public static float Luminance(Color c)
    {
        return .2126f * Lin(c.r) + .7152f * Lin(c.g) + .0722f * Lin(c.b);
    }
    static float Lin(float v) { return v <= .04045f ? v / 12.92f : Mathf.Pow((v + .055f) / 1.055f, 2.4f); }
    public static float Contrast(Color a, Color b)
    {
        float la = Luminance(a), lb = Luminance(b);
        return (Mathf.Max(la, lb) + .05f) / (Mathf.Min(la, lb) + .05f);
    }

    static void Style(string name, Color label, Color fill)
    {
        float c = Contrast(label, fill);
        Check(name + ": label / fill " + c.ToString("0.00") + ":1 >= " + MinContrast, c >= MinContrast);
    }

    static void Styles()
    {
        Style("atlas log selected tab / sub-tab / WATCH REPLAY / STOP (bone on SelectFill)", AtlasLogUi.Body, AtlasLogUi.SelectFill);
        Style("atlas log idle tab (muted on indigo)", AtlasLogUi.Muted, AtlasLogUi.Idle);
        Style("atlas log COLLECT chip (ink on yellow)", AtlasLogUi.Ink, AtlasLogHomeButton.BubbleYellow);
        Style("atlas log category pill / PLAY chip (ink on teal)", AtlasLogUi.Ink, AtlasLogUi.Accent);
        Style("leaderboard filled action: SIGN IN, RETRY, SYNC NOW (bone on InfoDeep)", AkiraPalette.Bone, TagPalette.InfoDeep);
        Style("leaderboard outline button (bone on card)", AkiraPalette.Bone, AkiraPalette.Card);
        Style("dock LOCK IN (ink on cyan)", DockArt.Ink, DockArt.Cyan);
        Style("dock LOCKED IN (cyan on gun metal)", DockPopup.LockedInLabel, DockPopup.LockedInFill);
        Style("dock BUY (ink on gold)", DockArt.Ink, DockArt.Gold);
        // the neon cyan stays a TYPE / accent colour: it fails under bone type, which is why nothing fills with it
        Check("bone on the neon cyan is unreadable (" + Contrast(AkiraPalette.Bone, TagPalette.Info).ToString("0.00") + ":1), so it is not a fill",
              Contrast(AkiraPalette.Bone, TagPalette.Info) < MinContrast);
    }

    static readonly Regex NeonFill = new Regex(
        @"(Frame|frame|[Cc]hip|Tab|tab)\w*\.color\s*=.*\b(AtlasLogUi\.Select|TagPalette\.Info|AkiraPalette\.Cyan)\b(?!\w)|" +
        @"NewImage\([^;]*cx_tab""\)\s*,\s*AtlasLogUi\.Select\b(?!Fill)|" +
        @"(AddButton|MakeButton|ButtonWith)\([^;]*(AtlasLogUi\.Select|TagPalette\.Info|AkiraPalette\.Cyan)\b(?!\w)[^;]*,\s*true\)");

    static void Sources()
    {
        int hits = 0;
        foreach (var path in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
        {
            var lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].TrimStart();
                if (l.StartsWith("//")) continue;
                if (!NeonFill.IsMatch(l)) continue;
                hits++;
                Check(path + ":" + (i + 1) + " fills a chip / filled button with the neon cyan: " + l, false);
            }
        }
        Check("no chip, tab or filled button is filled with the neon cyan (" + hits + " found)", hits == 0);
    }

    // The atlas log as the player gets it: every cx_tab chip (tabs, sub-tabs, WATCH REPLAY, pills, collect chips) keeps its
    // label readable on its fill (the sprite's body is white, so the fill is the Image colour).
    static void AtlasLogEntries()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "pause-contrast-killcam");
        Directory.CreateDirectory(tmp);
        KillCamArchive.DirectoryOverride = tmp;
        try
        {
            File.WriteAllBytes(KillCamArchive.FilePath, new byte[] { 0 });
            PlayerPrefs.SetString(KillCamArchive.PrefsKey,
                new KillCamArchive.Record { score = 1234, utcTicks = 638000000000000000L, ship = 1, world = "Storm", killer = "x" }.Format());
            DeveloperUnlocks.SetEnabled(true);
            global::AtlasLog.Reload();
            var panel = AtlasLogPanel.Open(null);
            panel.Refresh();
            panel.ShowGrid();
            panel.ShowCategory(AtlasLogPanel.Tabs[0]);
            panel.SkipAnimations();
            Chips(panel, "grid");
            var log = global::AtlasLog.Find(KillCamArchive.AtlasLogId);
            Check("LAST STAND exists", log != null);
            if (log != null)
            {
                panel.ShowDetail(log);
                panel.SkipAnimations();
                Check("WATCH REPLAY shows on LAST STAND with a saved kill cam", panel.WatchFrame != null && panel.WatchFrame.gameObject.activeInHierarchy);
                if (panel.WatchFrame != null)
                {
                    var label = panel.WatchFrame.GetComponentInChildren<Text>(true);
                    float c = label == null ? 0f : Contrast(label.color, panel.WatchFrame.color);
                    Check("WATCH REPLAY label / fill " + c.ToString("0.00") + ":1 >= " + MinContrast, c >= MinContrast);
                }
                Chips(panel, "LAST STAND");
            }
            foreach (var e in global::AtlasLog.Entries)
                if (e.category == AtlasLogCategory.Worlds)
                {
                    panel.ShowDetail(e);
                    panel.SkipAnimations();
                    Chips(panel, e.name + " (INFO | BACKDROPS)");
                    break;
                }
            Object.DestroyImmediate(panel.gameObject);
        }
        finally
        {
            KillCamArchive.DirectoryOverride = null;
            DeveloperUnlocks.SetEnabled(false);
        }
    }

    static void Chips(AtlasLogPanel panel, string where)
    {
        int n = 0, bad = 0;
        foreach (var img in panel.GetComponentsInChildren<Image>(false))
        {
            if (img.sprite == null || img.sprite.name != "cx_tab" || !img.gameObject.activeInHierarchy) continue;
            foreach (Transform child in img.transform)
            {
                var t = child.GetComponent<Text>();
                if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                n++;
                float c = Contrast(t.color, img.color);
                if (c < MinContrast) { bad++; Check(where + ": chip " + img.name + " \"" + t.text + "\" " + c.ToString("0.00") + ":1", false); }
            }
        }
        Check(where + ": " + n + " labelled atlas log chips, every label >= " + MinContrast + ":1", n > 0 && bad == 0);
    }
}
