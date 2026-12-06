using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// The forced-update check (ForceUpdate, ForceUpdateRules, ForceUpdateCard / ForceUpdateChip, docs/force-update.md):
//   * the decision for every case: below minBuild (UPDATE REQUIRED), below latestBuild only (the chip), up to date,
//     missing / mistyped data, offline with a cached block, offline with no cache (and a cache the server never sent),
//     a bad platform key, and the developer override (dev builds never block on the server's word);
//   * the service: the launch read's timeout, a late answer, the cache it writes and clears, the re-check on resume;
//   * the build number (AppBuild.Parse, the baked file ForceUpdateBuildStamp writes for each store);
//   * the card: blocks PLAY, a run from the menu and TAP TO START; Back is swallowed; UPDATE opens the platform's store
//     page; Bone type >= 4.5:1 on its fills (UiContrastTest's helper); on a range of devices (the screen-fit rig) the
//     card and the chip sit inside the safe area with finger-sized buttons, and the chip clears the home screen's
//     logo and buttons.
// PAUSE_FORCE_UPDATE_SHEET=<dir> also writes the card and the chip over the home screen as PNGs there (the still sheet).
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod ForceUpdateTest.Run
public static class ForceUpdateTest
{
    static int fails, checks;
    static void Check(string what, bool ok)
    {
        checks++;
        Debug.Log((ok ? "[FORCEUPD] PASS  " : "[FORCEUPD] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const int Build = 10037;
    const string Ios = ForceUpdateRules.Ios, Android = ForceUpdateRules.Android;
    static readonly string[] Keys = { ForceUpdate.CacheKey, ForceUpdate.ChipDismissedKey, ForceUpdate.DebugKey, "HasDoneTut" };

    public static int Execute()
    {
        fails = 0; checks = 0;
        var saved = new Dictionary<string, string>();
        foreach (var k in Keys) saved[k] = PlayerPrefs.HasKey(k) ? (k == ForceUpdate.ChipDismissedKey || k == ForceUpdate.DebugKey ? "i" + PlayerPrefs.GetInt(k) : "s" + PlayerPrefs.GetString(k)) : null;
        var instance = ForceUpdate.Instance;
        var opener = ExternalLinks.Opener;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Decisions();
            MissingAndBadData();
            Cache();
            DevOverride();
            ServiceFlow();
            BuildNumber();
            StoreUrls();
            BlocksPlay();
            BlocksTapToStart();
            CardLook();
            Fit();
        }
        finally
        {
            if (ForceUpdateCard.Current != null) ForceUpdateCard.Current.Close();
            ForceUpdateChip.CloseCurrent();
            ForceUpdate.Instance = instance;
            ExternalLinks.Opener = opener;
            ExternalLinks.ResetGuard();
            MenuNav.Reset();
            BackNavigator.ResetHooks();
            foreach (var kv in saved)
            {
                if (kv.Value == null) PlayerPrefs.DeleteKey(kv.Key);
                else if (kv.Value[0] == 'i') PlayerPrefs.SetInt(kv.Key, int.Parse(kv.Value.Substring(1)));
                else PlayerPrefs.SetString(kv.Key, kv.Value.Substring(1));
            }
        }
        Debug.Log("[FORCEUPD] " + checks + " checks, " + fails + " failed");
        return fails;
    }

    // ---- fixtures ----

    static Dictionary<string, object> Doc(object minIos, object minAndroid, object latestIos, object latestAndroid)
    {
        var d = new Dictionary<string, object>();
        var min = new Dictionary<string, object>();
        var latest = new Dictionary<string, object>();
        if (minIos != null) min[Ios] = minIos;
        if (minAndroid != null) min[Android] = minAndroid;
        if (latestIos != null) latest[Ios] = latestIos;
        if (latestAndroid != null) latest[Android] = latestAndroid;
        d[ForceUpdateRules.MinField] = min;
        d[ForceUpdateRules.LatestField] = latest;
        return d;
    }

    static AppVersionConfig Cfg(long min, long latest) { return ForceUpdateRules.Parse(Doc(min, min, latest, latest), 1); }

    sealed class FakeSource : IAppConfigSource
    {
        public int calls;
        public Action<ConfigFetch, AppVersionConfig> pending;
        public bool answerNow;
        public ConfigFetch status = ConfigFetch.Ok;
        public AppVersionConfig config;
        public void Fetch(Action<ConfigFetch, AppVersionConfig> done)
        {
            calls++;
            if (answerNow) done(status, config);
            else pending = done;
        }
        public void Answer(ConfigFetch s, AppVersionConfig c) { var p = pending; pending = null; if (p != null) p(s, c); }
    }

    static float now;

    static ForceUpdate Service(IAppConfigSource src, int build = Build, string platform = Android, bool dev = false)
    {
        now = 10f;
        var f = new ForceUpdate(src, () => now) { Build = () => build, Platform = () => platform, DevBuild = () => dev };
        f.ResetDecision();   // the constructor decided with the default seams
        return f;
    }

    static void ClearPrefs()
    {
        PlayerPrefs.DeleteKey(ForceUpdate.CacheKey);
        PlayerPrefs.DeleteKey(ForceUpdate.ChipDismissedKey);
        PlayerPrefs.DeleteKey(ForceUpdate.DebugKey);
    }

    // ---- the decision ----

    static void Decisions()
    {
        foreach (var p in new[] { Ios, Android })
        {
            Check(p + ": below minBuild -> UPDATE REQUIRED", ForceUpdateRules.Decide(Build, p, Cfg(Build + 1, Build + 1)) == UpdateNeed.Required);
            Check(p + ": below minBuild and latestBuild -> required wins", ForceUpdateRules.Decide(Build, p, Cfg(Build + 1, Build + 5)) == UpdateNeed.Required);
            Check(p + ": below latestBuild only -> the chip", ForceUpdateRules.Decide(Build, p, Cfg(Build - 1, Build + 1)) == UpdateNeed.Available);
            Check(p + ": at minBuild and latestBuild -> up to date", ForceUpdateRules.Decide(Build, p, Cfg(Build, Build)) == UpdateNeed.None);
            Check(p + ": above both -> up to date", ForceUpdateRules.Decide(Build + 3, p, Cfg(Build, Build + 1)) == UpdateNeed.None);
            Check(p + ": minBuild above latestBuild (a typo) still requires", ForceUpdateRules.Decide(Build, p, Cfg(Build + 1, Build - 9)) == UpdateNeed.Required);
        }
        // per platform: iOS review lags, so Android can be forced while iOS is not
        var split = ForceUpdateRules.Parse(Doc(Build - 1, Build + 1, Build, Build + 1), 1);
        Check("per platform: android forced, ios untouched by the same document",
              ForceUpdateRules.Decide(Build, Android, split) == UpdateNeed.Required && ForceUpdateRules.Decide(Build, Ios, split) == UpdateNeed.None);
        Check("the default document (minBuild 10037 everywhere) blocks nobody on 1.2.2",
              ForceUpdateRules.Decide(10037, Ios, Cfg(10037, 10037)) == UpdateNeed.None && ForceUpdateRules.Decide(10037, Android, Cfg(10037, 10037)) == UpdateNeed.None);
    }

    static void MissingAndBadData()
    {
        Check("missing: no config at all -> play", ForceUpdateRules.Decide(Build, Android, null) == UpdateNeed.None);
        Check("missing: an empty document -> play", ForceUpdateRules.Decide(Build, Android, ForceUpdateRules.Parse(new Dictionary<string, object>(), 1)) == UpdateNeed.None);
        Check("missing: a null document -> play", ForceUpdateRules.Decide(Build, Android, ForceUpdateRules.Parse(null, 1)) == UpdateNeed.None);
        Check("missing: minBuild without this platform -> play", ForceUpdateRules.Decide(Build, Android, ForceUpdateRules.Parse(Doc(99999L, null, null, null), 1)) == UpdateNeed.None);
        var notMap = new Dictionary<string, object> { { ForceUpdateRules.MinField, 99999L }, { ForceUpdateRules.LatestField, "99999" } };
        Check("bad: minBuild / latestBuild not maps -> play", ForceUpdateRules.Decide(Build, Android, ForceUpdateRules.Parse(notMap, 1)) == UpdateNeed.None);
        foreach (var bad in new object[] { "99999", true, 99999.5, -5L, 0L, 1e12, double.NaN, new Dictionary<string, object>() })
            Check("bad: minBuild.android = " + (bad is Dictionary<string, object> ? "{}" : bad.ToString()) + " is no rule",
                  ForceUpdateRules.Decide(Build, Android, ForceUpdateRules.Parse(Doc(null, bad, null, null), 1)) == UpdateNeed.None);
        Check("a whole double (the console's number) counts", ForceUpdateRules.Decide(Build, Android, ForceUpdateRules.Parse(Doc(null, 99999.0, null, null), 1)) == UpdateNeed.Required);
        Check("an int counts", ForceUpdateRules.Decide(Build, Android, ForceUpdateRules.Parse(Doc(null, 99999, null, null), 1)) == UpdateNeed.Required);
        // bad platform keys: wrong case, another platform's name -> ignored
        var keys = new Dictionary<string, object>
        {
            { ForceUpdateRules.MinField, new Dictionary<string, object> { { "Android", 99999L }, { "iOS", 99999L }, { "web", 99999L }, { "ANDROID", 99999L } } },
            { ForceUpdateRules.LatestField, new Dictionary<string, object> { { "Ios", 99999L }, { "droid", 99999L } } },
        };
        var parsed = ForceUpdateRules.Parse(keys, 1);
        Check("bad platform key: wrong-case / unknown keys are ignored on both platforms",
              ForceUpdateRules.Decide(Build, Android, parsed) == UpdateNeed.None && ForceUpdateRules.Decide(Build, Ios, parsed) == UpdateNeed.None);
        foreach (var plat in new[] { null, "", "webgl", "Android", "IOS", "mac" })
            Check("bad client platform '" + plat + "' is never told to update", ForceUpdateRules.Decide(Build, plat, Cfg(99999, 99999)) == UpdateNeed.None);
        Check("an unknown build (0) is never told to update", ForceUpdateRules.Decide(0, Android, Cfg(99999, 99999)) == UpdateNeed.None);
    }

    static void Cache()
    {
        var server = Cfg(Build + 1, Build + 1);
        var local = Cfg(Build + 1, Build + 1);
        local.fromServer = false;
        Check("offline with a cached block from the server -> still blocked",
              ForceUpdateRules.Decide(Build, Android, ForceUpdateRules.Effective(ConfigFetch.Failed, null, server)) == UpdateNeed.Required);
        Check("no answer yet, cached block from the server -> blocked at once",
              ForceUpdateRules.Decide(Build, Android, ForceUpdateRules.Effective(null, null, server)) == UpdateNeed.Required);
        Check("offline with no cache -> play", ForceUpdateRules.Decide(Build, Android, ForceUpdateRules.Effective(ConfigFetch.Failed, null, null)) == UpdateNeed.None);
        Check("offline with a cache the server never sent -> play",
              ForceUpdateRules.Decide(Build, Android, ForceUpdateRules.Effective(ConfigFetch.Failed, null, local)) == UpdateNeed.None);
        Check("a fresh read beats the cache", ForceUpdateRules.Decide(Build, Android, ForceUpdateRules.Effective(ConfigFetch.Ok, Cfg(Build, Build), server)) == UpdateNeed.None);
        Check("the document gone -> no rule, whatever the cache said", ForceUpdateRules.Effective(ConfigFetch.Missing, null, server) == null);
        var round = ForceUpdateRules.FromCache(ForceUpdateRules.ToCache(Cfg(10040, 10041)));
        Check("the cache round-trips", round != null && round.fromServer && round.minAndroid == 10040 && round.latestIos == 10041);
        Check("a corrupt cache is no cache", ForceUpdateRules.FromCache("{not json") == null && ForceUpdateRules.FromCache("") == null);
        Check("a cache with nonsense numbers is no rule",
              ForceUpdateRules.Decide(Build, Android, ForceUpdateRules.FromCache("{\"minAndroid\":-4,\"minIos\":2000000000,\"fromServer\":true}")) == UpdateNeed.None);
    }

    static void DevOverride()
    {
        Check("dev build: the server's UPDATE REQUIRED becomes the chip (never blocks)", ForceUpdateRules.ForBuildKind(UpdateNeed.Required, true, null) == UpdateNeed.Available);
        Check("dev build: override CARD shows the card", ForceUpdateRules.ForBuildKind(UpdateNeed.None, true, UpdateNeed.Required) == UpdateNeed.Required);
        Check("dev build: override CHIP shows the chip", ForceUpdateRules.ForBuildKind(UpdateNeed.Required, true, UpdateNeed.Available) == UpdateNeed.Available);
        Check("release build: the override does nothing", ForceUpdateRules.ForBuildKind(UpdateNeed.None, false, UpdateNeed.Required) == UpdateNeed.None);
        Check("release build: the server's word stands", ForceUpdateRules.ForBuildKind(UpdateNeed.Required, false, null) == UpdateNeed.Required);

        ClearPrefs();
        var src = new FakeSource { answerNow = true, config = Cfg(Build + 1, Build + 1) };
        var dev = Service(src, dev: true);
        dev.Check();
        Check("dev service: a too-old build only gets the chip", dev.Need == UpdateNeed.Available && !dev.HoldsStart);
        ForceUpdate.Instance = dev;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);   // (UPDATE CHECK is a developer-mode tool)
        ForceUpdate.SetDebugOverride(UpdateNeed.Required);
        Check("dev service: override CARD -> required (" + ForceUpdate.DebugLabel(ForceUpdate.DebugOverride) + ")", dev.Need == UpdateNeed.Required && ForceUpdate.DebugLabel(ForceUpdate.DebugOverride) == "UPDATE CHECK  CARD");
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        ForceUpdate.DeveloperModeChanged();   // (DeveloperUnlocks.Changed in the game)
        Check("dev service, developer mode switched OFF: the saved CARD override no longer applies (back to the chip)", dev.Need == UpdateNeed.Available);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        ForceUpdate.DeveloperModeChanged();
        Check("... developer mode back ON: the card again", dev.Need == UpdateNeed.Required);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        ForceUpdate.SetDebugOverride(null);
        Check("dev service: override REAL -> back to the chip", dev.Need == UpdateNeed.Available);
        Check("override cycles REAL -> CHIP -> CARD -> REAL",
              ForceUpdate.NextDebug(null) == UpdateNeed.Available && ForceUpdate.NextDebug(UpdateNeed.Available) == UpdateNeed.Required && ForceUpdate.NextDebug(UpdateNeed.Required) == null);
        var release = Service(new FakeSource { answerNow = true, config = Cfg(Build, Build) });
        PlayerPrefs.SetInt(ForceUpdate.DebugKey, 2);
        release.Check();
        Check("release service: the override key is ignored", release.Need == UpdateNeed.None);
        Check("the editor counts as a dev build", ForceUpdate.DefaultDevBuild());
        ClearPrefs();
        ForceUpdate.Instance = null;
    }

    // ---- the service ----

    static void ServiceFlow()
    {
        ClearPrefs();
        var src = new FakeSource();
        var f = Service(src);
        Check("before the read: nothing asked of the player", f.Need == UpdateNeed.None && f.State == ForceUpdate.Phase.Idle && !f.HoldsStart);
        f.Check();
        Check("the read is out: TAP TO START / PLAY wait for it", f.Pending && f.HoldsStart && src.calls == 1);
        f.Check();
        Check("a second check while one is out is not a second read", src.calls == 1);
        now += ForceUpdate.TimeoutSeconds - .1f; f.Tick();
        Check("still waiting just under the timeout", f.HoldsStart);
        now += .2f; f.Tick();
        Check("timeout: no cache -> the player plays (fail open)", !f.HoldsStart && f.Need == UpdateNeed.None && f.State == ForceUpdate.Phase.Settled);
        src.Answer(ConfigFetch.Ok, Cfg(Build + 1, Build + 1));
        Check("a late answer still counts: UPDATE REQUIRED", f.Need == UpdateNeed.Required && f.HoldsStart);
        var cached = ForceUpdate.Cached();
        Check("the server's answer is cached", cached != null && cached.fromServer && cached.minAndroid == Build + 1);

        // next launch, offline: the cached block holds at once and after the failed read
        var src2 = new FakeSource();
        var g = Service(src2);
        Check("next launch: the cached server block shows before any answer", g.Need == UpdateNeed.Required);
        g.Check();
        src2.Answer(ConfigFetch.Failed, null);
        Check("offline with a cached block -> still blocked", g.Need == UpdateNeed.Required);
        // a resume re-reads; the player updated? no: the server lowered the rule
        g.OnResume();
        Check("resume with the card up re-reads", src2.calls == 2);
        src2.Answer(ConfigFetch.Ok, Cfg(Build, Build));
        Check("... the rule was lowered: the card goes", g.Need == UpdateNeed.None);
        Check("... and the cache now says so", ForceUpdate.Cached() != null && ForceUpdate.Cached().minAndroid == Build);

        // the player updated: the new build is above the cached rule
        PlayerPrefs.SetString(ForceUpdate.CacheKey, ForceUpdateRules.ToCache(Cfg(Build + 1, Build + 1)));
        var h = Service(new FakeSource(), build: Build + 1);
        Check("after updating, the old cached rule no longer blocks", h.Need == UpdateNeed.None);

        // document deleted: cache cleared
        var src3 = new FakeSource { answerNow = true, status = ConfigFetch.Missing };
        var m = Service(src3);
        Check("cached block before the read", m.Need == UpdateNeed.Required);
        m.Check();
        Check("the document gone -> play, and the cache is cleared", m.Need == UpdateNeed.None && ForceUpdate.Cached() == null);

        // offline, no cache
        ClearPrefs();
        var n = Service(new FakeSource { answerNow = true, status = ConfigFetch.Failed });
        n.Check();
        Check("offline with no cache -> play", n.Need == UpdateNeed.None && !n.HoldsStart);
        // a source that throws
        var t = Service(new ThrowingSource());
        t.Check();
        Check("a source that throws -> play", t.Need == UpdateNeed.None && !t.HoldsStart);
        // Ok with no config is a failure, not a rule
        var o = Service(new FakeSource { answerNow = true, status = ConfigFetch.Ok, config = null });
        o.Check();
        Check("Ok without a document body -> treated as a failed read", o.Need == UpdateNeed.None && o.LastFetch == ConfigFetch.Failed);

        // resume throttle: up to date, a resume soon after does not re-read; later it does
        var src4 = new FakeSource { answerNow = true, config = Cfg(Build, Build) };
        var r = Service(src4);
        r.Check();
        r.OnResume();
        Check("resume right after a read: no new read", src4.calls == 1);
        now += ForceUpdate.ResumeRecheckSeconds + 1f;
        r.OnResume();
        Check("resume much later: a new read", src4.calls == 2);
        // a stale answer from an older read is ignored
        var src5 = new FakeSource();
        var s = Service(src5);
        s.Check();
        var first = src5.pending;
        now += ForceUpdate.TimeoutSeconds + 1f; s.Tick();
        now += ForceUpdate.ResumeRecheckSeconds + 1f; s.OnResume();
        src5.Answer(ConfigFetch.Ok, Cfg(Build, Build));
        first(ConfigFetch.Ok, Cfg(Build + 9, Build + 9));
        Check("an older read answering late does not override the newer one", s.Need == UpdateNeed.None);

        // the chip: dismissed once per latestBuild
        ClearPrefs();
        var c = Service(new FakeSource { answerNow = true, config = Cfg(Build - 1, Build + 1) });
        c.Check();
        Check("below latest only: the chip is wanted and nothing is held", c.ChipWanted && !c.HoldsStart && c.LatestWanted == Build + 1);
        c.DismissChip();
        Check("dismissed: not again for this latestBuild", !c.ChipWanted && PlayerPrefs.GetInt(ForceUpdate.ChipDismissedKey) == Build + 1);
        var c2 = Service(new FakeSource { answerNow = true, config = Cfg(Build - 1, Build + 2) });
        c2.Check();
        Check("a newer latestBuild shows it again", c2.ChipWanted);
        ClearPrefs();
    }

    sealed class ThrowingSource : IAppConfigSource
    {
        public void Fetch(Action<ConfigFetch, AppVersionConfig> done) { throw new InvalidOperationException("boom"); }
    }

    // ---- the build number ----

    static void BuildNumber()
    {
        Check("parse: 10037", AppBuild.Parse("10037") == 10037 && AppBuild.Parse(" 10037\n") == 10037);
        Check("parse: junk is unknown (0)", AppBuild.Parse("") == 0 && AppBuild.Parse(null) == 0 && AppBuild.Parse("1.2.2") == 0 && AppBuild.Parse("-3") == 0 && AppBuild.Parse("abc") == 0);
        Check("ProjectSettings: 1.2.2 is build 10037 or later (" + PlayerSettings.Android.bundleVersionCode + ")",
              PlayerSettings.Android.bundleVersionCode >= 10037);
        Check("the Android stamp is the versionCode", ForceUpdateBuildStamp.NumberFor(BuildTarget.Android) == PlayerSettings.Android.bundleVersionCode);
        string marker = Environment.GetEnvironmentVariable(BuildScript.IosReleaseMarkerEnv);
        string over = Environment.GetEnvironmentVariable(BuildScript.IosBuildNumberEnv);
        try
        {
            Environment.SetEnvironmentVariable(BuildScript.IosReleaseMarkerEnv, "1");
            Environment.SetEnvironmentVariable(BuildScript.IosBuildNumberEnv, null);
            Check("the iOS release stamp is CFBundleVersion = the Android code",
                  ForceUpdateBuildStamp.NumberFor(BuildTarget.iOS) == PlayerSettings.Android.bundleVersionCode
                  && ForceUpdateBuildStamp.NumberFor(BuildTarget.iOS).ToString() == BuildScript.IosReleaseBuildNumber());
            Environment.SetEnvironmentVariable(BuildScript.IosBuildNumberEnv, "10050");
            Check("the iOS release stamp follows PAUSE_IOS_BUILD_NUMBER", ForceUpdateBuildStamp.NumberFor(BuildTarget.iOS) == 10050);
        }
        finally
        {
            Environment.SetEnvironmentVariable(BuildScript.IosReleaseMarkerEnv, marker);
            Environment.SetEnvironmentVariable(BuildScript.IosBuildNumberEnv, over);
        }
        Check("a desktop build has no store number", ForceUpdateBuildStamp.NumberFor(BuildTarget.StandaloneOSX) == 0);
        // the baked file is what AppBuild reads back (written and removed here: the real one is generated per build)
        string full = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ForceUpdateBuildStamp.AssetPath);
        bool existed = File.Exists(full);
        string before = existed ? File.ReadAllText(full) : null;
        try
        {
            ForceUpdateBuildStamp.Write(10044);
            Check("the stamp is read back by AppBuild", AppBuild.ReadBaked() == 10044);
        }
        finally
        {
            if (existed) { File.WriteAllText(full, before); AssetDatabase.ImportAsset(ForceUpdateBuildStamp.AssetPath); }
            else AssetDatabase.DeleteAsset(ForceUpdateBuildStamp.AssetPath);
        }
        Check("the baked file is gitignored", File.ReadAllText(Path.Combine(Application.dataPath, "../../.gitignore")).Contains("/Pause/Assets/Resources/BuildNumber.txt"));
        string mm = Path.Combine(Application.dataPath, "Plugins/iOS/PauseBundleInfo.mm");
        Check("iOS reads CFBundleVersion natively (PauseBundleInfo.mm)", File.Exists(mm) && File.ReadAllText(mm).Contains("CFBundleVersion") && File.ReadAllText(mm).Contains("PauseBundleVersion"));
        AppBuild.OverrideForTests(4321);
        Check("the override seam", AppBuild.Current == 4321);
        AppBuild.OverrideForTests(null);
    }

    // ---- the store page ----

    static void StoreUrls()
    {
        Check("iOS: the App Store page of app 6837574460", ForceUpdateRules.StoreUrl(Ios, null) == "https://apps.apple.com/app/id6837574460");
        Check("Android: the Play page of me.hapticgate.pause", ForceUpdateRules.StoreUrl(Android, null) == "https://play.google.com/store/apps/details?id=me.hapticgate.pause");
        var c = Cfg(1, 1);
        c.urlIos = "https://apps.apple.com/us/app/pause/id6837574460";
        c.urlAndroid = "https://evil.example.com/?https://play.google.com/";
        Check("the document may move the listing on the same store", ForceUpdateRules.StoreUrl(Ios, c) == c.urlIos);
        Check("... never to another site", ForceUpdateRules.StoreUrl(Android, c) == ForceUpdateRules.AndroidStoreUrl);
        c.urlAndroid = "http://play.google.com/store/apps/details?id=me.hapticgate.pause";
        Check("... never over http", ForceUpdateRules.StoreUrl(Android, c) == ForceUpdateRules.AndroidStoreUrl);
        Check("... an iOS page is not an Android one", !ForceUpdateRules.SafeStoreUrl(Android, ForceUpdateRules.IosStoreUrl));

        // the document's own fields (config/app: iosUrl / androidUrl, top level)
        var doc = Doc(Build, Build, Build, Build);
        doc[ForceUpdateRules.IosUrlField] = "https://apps.apple.com/app/id6837574460";
        doc[ForceUpdateRules.AndroidUrlField] = "https://play.google.com/store/apps/details?id=me.hapticgate.pause";
        var parsed = ForceUpdateRules.Parse(doc, 1);
        Check("iosUrl / androidUrl are read from the document",
              parsed.urlIos == ForceUpdateRules.IosStoreUrl && parsed.urlAndroid == ForceUpdateRules.AndroidStoreUrl
              && ForceUpdateRules.StoreUrl(Ios, parsed) == ForceUpdateRules.IosStoreUrl && ForceUpdateRules.StoreUrl(Android, parsed) == ForceUpdateRules.AndroidStoreUrl);
        doc[ForceUpdateRules.AndroidUrlField] = 42L;
        Check("a non-string URL falls back to the built-in page", ForceUpdateRules.StoreUrl(Android, ForceUpdateRules.Parse(doc, 1)) == ForceUpdateRules.AndroidStoreUrl);

        // the buttons open them
        var opened = new List<string>();
        ExternalLinks.Opener = u => opened.Add(u);
        foreach (var p in new[] { Ios, Android })
        {
            ClearPrefs();
            ExternalLinks.ResetGuard();
            opened.Clear();
            var f = Service(new FakeSource { answerNow = true, config = Cfg(Build + 1, Build + 1) }, platform: p);
            f.Check();
            var card = ForceUpdateCard.Show(f);
            card.UpdateButton.onClick.Invoke();
            string want = p == Ios ? ForceUpdateRules.IosStoreUrl : ForceUpdateRules.AndroidStoreUrl;
            Check(p + ": UPDATE on the card opens " + want, opened.Count == 1 && opened[0] == want);
            card.Close();
            ExternalLinks.ResetGuard();
            var chipService = Service(new FakeSource { answerNow = true, config = Cfg(Build - 1, Build + 1) }, platform: p);
            chipService.Check();
            var chip = ForceUpdateChip.Show(chipService);
            chip.UpdateButton.onClick.Invoke();
            Check(p + ": UPDATE on the chip opens the same page", opened.Count == 2 && opened[1] == want);
            chip.CloseButton.onClick.Invoke();
            Check(p + ": X dismisses the chip for this version", ForceUpdateChip.Current == null && !chipService.ChipWanted);
        }
        ExternalLinks.Opener = null;
        ClearPrefs();
    }

    // ---- the card blocks play ----

    static void BlocksPlay()
    {
        ClearPrefs();
        var loads = new List<string>();
        MenuNav.Reset();
        MenuNav.Playing = () => false;
        MenuNav.ActiveScene = () => BackNavigator.HomeScene;
        MenuNav.LoadSync = s => loads.Add(s);
        PlayerPrefs.SetString("HasDoneTut", "true");
        var go = new GameObject("~startMenuProbe");
        try
        {
            var menu = go.AddComponent<startMenu>();
            var f = Service(new FakeSource { answerNow = true, config = Cfg(Build + 1, Build + 1) });
            f.Check();
            ForceUpdate.Instance = f;
            ForceUpdatePresenter.Sync(f);
            var card = ForceUpdateCard.Current;
            Check("UPDATE REQUIRED: the card is up", card != null && ForceUpdate.BlocksPlay);
            menu.play();
            Check("PLAY does nothing while the card is up", loads.Count == 0);
            MenuNav.Load(ForceUpdate.GameScene);
            Check("no menu button can start a run (MenuNav refuses gameS1)", loads.Count == 0);
            MenuNav.Load(BackNavigator.OptionsScene);
            Check("... other menu scenes still load (nothing else is broken)", loads.Count == 1 && loads[0] == BackNavigator.OptionsScene);
            loads.Clear();
            MenuNav.ActiveScene = () => ForceUpdate.GameScene;
            MenuNav.Load(ForceUpdate.GameScene);
            Check("a run already going may replay (the card waits for the menu)", loads.Count == 1);
            MenuNav.ActiveScene = () => BackNavigator.HomeScene;
            loads.Clear();
            Check("the scrim covers the screen and takes taps", card != null && card.Scrim.raycastTarget && card.Scrim.rectTransform.anchorMin == Vector2.zero && card.Scrim.rectTransform.anchorMax == Vector2.one);
            Check("the card sits over every other overlay (" + ForceUpdateCard.SortingOrder + ")",
                  card != null && card.GetComponent<Canvas>().sortingOrder > Season2Popup.SortingOrder && card.GetComponent<Canvas>().sortingOrder > 30000);
            Check("the card is the top Back layer and swallows Back", card != null && BackNavigator.Top == (object)card);
            int quits = 0;
            BackNavigator.QuitApplication = () => quits++;
            BackNavigator.Platform = () => RuntimePlatform.Android;
            BackNavigator.Back();
            Check("... Back neither closes it nor quits", ForceUpdateCard.Current == card && quits == 0);
            BackNavigator.ResetHooks();
            Check("the card says UPDATE REQUIRED with one button", card.TitleText.text == ForceUpdateCard.Title && card.GetComponentsInChildren<Button>(true).Length == 1);
            Check("the note names the builds", card.NoteText.text == "BUILD " + Build + "  /  NEEDS " + (Build + 1));
            // pending launch read: PLAY waits too
            ForceUpdateCard.Current.Close();
            ClearPrefs();   // no cached block: this launch only waits for its read
            var p = Service(new FakeSource());
            p.Check();
            ForceUpdate.Instance = p;
            menu.play();
            Check("PLAY waits while the launch check is out", loads.Count == 0 && ForceUpdateCard.Current == null);
            now += ForceUpdate.TimeoutSeconds + .1f; p.Tick();
            menu.play();
            Check("... and plays once it timed out (fail open)", loads.Count == 1 && loads[0] == ForceUpdate.GameScene);
            loads.Clear();
            // up to date: nothing in the way
            var u = Service(new FakeSource { answerNow = true, config = Cfg(Build, Build) });
            u.Check();
            ForceUpdate.Instance = u;
            ForceUpdatePresenter.Sync(u);
            Check("up to date: no card, no chip", ForceUpdateCard.Current == null && ForceUpdateChip.Current == null);
            menu.play();
            Check("up to date: PLAY starts the run", loads.Count == 1 && loads[0] == ForceUpdate.GameScene);
            // the card goes when the decision lifts (resume after updating / the rule lowered)
            var src = new FakeSource { answerNow = true, config = Cfg(Build + 1, Build + 1) };
            var w = Service(src);
            w.Check();
            ForceUpdate.Instance = w;
            ForceUpdatePresenter.Sync(w);
            Check("required again: card up", ForceUpdateCard.Current != null);
            src.config = Cfg(Build, Build);
            w.OnResume();
            ForceUpdatePresenter.Sync(w);
            Check("resume, the rule lowered: the card closes and PLAY works", ForceUpdateCard.Current == null && !ForceUpdate.BlocksPlay);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            if (ForceUpdateCard.Current != null) ForceUpdateCard.Current.Close();
            ForceUpdate.Instance = null;
            MenuNav.Reset();
            ClearPrefs();
        }
    }

    static void BlocksTapToStart()
    {
        ClearPrefs();
        var device = FitDevice.Find("and-1080x2340-notch") ?? FitDevice.All[0];
        EditorSceneLoader.Open(BackNavigator.HomeScene);
        var playDue = HomeIntro.PlayDue;
        HomeIntro intro = null;
        try
        {
            using (var rig = new ScreenFitRig(device, 2.85f))
            {
                UiScaleFloor.AttachScene();
                rig.Sync();
                intro = ScreenFitScreens.IntroStage(rig, "Verdant");
                HomeIntro.PlayDue = () => false;
                float real = 0f;
                for (int i = 0; i < 12; i++) intro.Step(1f / 60f);
                while (intro.Sim.stage != IntroSim.Stage.Ready && real < 12f) { intro.Step(1f / 60f); real += 1f / 60f; }
                Check("the intro reaches TAP TO START", intro.Sim.stage == IntroSim.Stage.Ready);
                var pending = Service(new FakeSource());
                pending.Check();
                ForceUpdate.Instance = pending;
                Check("TAP TO START waits while the launch check is out", !intro.Tap() && intro.Sim.stage == IntroSim.Stage.Ready);
                var required = Service(new FakeSource { answerNow = true, config = Cfg(Build + 1, Build + 1) });
                required.Check();
                ForceUpdate.Instance = required;
                intro.Step(1f / 60f);
                Check("TAP TO START refuses a build that must update", !intro.Tap() && intro.Sim.stage == IntroSim.Stage.Ready);
                Check("... Android Back is consumed and goes nowhere", intro.OnBackPressed() && intro.Sim.stage == IntroSim.Stage.Ready);
                var fine = Service(new FakeSource { answerNow = true, config = Cfg(Build, Build) });
                fine.Check();
                ForceUpdate.Instance = fine;
                intro.Step(1f / 60f);
                Check("up to date: TAP TO START hands over", intro.Tap() && intro.Sim.stage == IntroSim.Stage.HandOff);
            }
        }
        finally
        {
            HomeIntro.PlayDue = playDue;
            ForceUpdate.Instance = null;
            if (intro != null) { TestHarness.Send(intro, "OnDestroy"); UnityEngine.Object.DestroyImmediate(intro.gameObject); }
            ClearPrefs();
        }
    }

    // ---- the look ----

    static Color SpriteCentre(Sprite s)
    {
        if (s == null) return Color.magenta;
        string path = AssetDatabase.GetAssetPath(s.texture);
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(path));
        var r = s.rect;
        var c = tex.GetPixel((int)r.center.x, (int)r.center.y);
        UnityEngine.Object.DestroyImmediate(tex);
        return c;
    }

    static Color Mul(Color a, Color b) { return new Color(a.r * b.r, a.g * b.g, a.b * b.b, 1f); }

    static void Contrast(string what, Color text, Color fill)
    {
        float c = UiContrastTest.Contrast(text, fill);
        Check(what + ": " + c.ToString("0.00") + ":1 >= " + UiContrastTest.MinContrast, c >= UiContrastTest.MinContrast);
    }

    static void CardLook()
    {
        ClearPrefs();
        var f = Service(new FakeSource { answerNow = true, config = Cfg(Build + 1, Build + 1) });
        f.Check();
        var card = ForceUpdateCard.Show(f);
        try
        {
            Color panel = Mul(SpriteCentre(card.Frame.sprite), card.Frame.color);
            Color slab = Mul(SpriteCentre(card.Slab.sprite), card.Slab.color);
            var img = card.UpdateButton.targetGraphic as Image;
            Color button = Mul(SpriteCentre(img.sprite), img.color);
            Contrast("card title on the WARN slab", card.TitleText.color, slab);
            Contrast("card message on the panel", card.MessageText.color, panel);
            Contrast("card note on the panel", card.NoteText.color, panel);
            Contrast("UPDATE label on its button", card.UpdateButton.GetComponentInChildren<Text>().color, button);
            Check("the title slab is the WARN slab (TagPalette.SlabWarn)", card.Slab.sprite != null && card.Slab.sprite == Resources.Load<Sprite>(TagPalette.SlabWarn));
            Check("type is 18 units or more", card.NoteText.fontSize >= 18 && card.MessageText.fontSize >= 18);
            var chip = ForceUpdateChip.Show(f);
            Color plate = Mul(SpriteCentre(chip.Plate.sprite), chip.Plate.color);
            Contrast("chip label on its plate", chip.LabelText.color, plate);
            var ci = chip.CloseButton.targetGraphic as Image;
            Contrast("chip X on its button", chip.CloseButton.GetComponentInChildren<Text>().color, Mul(SpriteCentre(ci.sprite), ci.color));
            var ui = chip.UpdateButton.targetGraphic as Image;
            Contrast("chip UPDATE on its button", chip.UpdateButton.GetComponentInChildren<Text>().color, Mul(SpriteCentre(ui.sprite), ui.color));
            chip.Close();
        }
        finally { card.Close(); ClearPrefs(); }
    }

    // ---- the fit ----

    static IEnumerable<FitDevice> FitDevices()
    {
        foreach (var id in new[] { "and-480x854", "and-1080x2340-notch", "and-1080x2400-gesture", "flip7-1080x2520", "flip7-cover-948x1048", "iphone-se", "iphone-16pm", "ipad-pro", "tab-1024x768" })
        {
            var d = FitDevice.Find(id);
            if (d != null) yield return d;
            else Check("fit device " + id + " exists", false);
        }
        foreach (var d in ResponsiveLayoutTest.Devices)
            if (d.id == "r-1080x1350" || d.id == "r-cover-948x1048-dense" || d.id == "r-mac-900x1400") yield return d;
    }

    static readonly HashSet<string> LayoutKinds = new HashSet<string> { "OFFSCREEN", "SAFE", "CUTOUT", "CORNER", "HOMEBAR", "TAPSIZE", "OVERLAP", "TRUNC", "SMALLTEXT" };

    static void Fit()
    {
        string sheet = Environment.GetEnvironmentVariable("PAUSE_FORCE_UPDATE_SHEET");
        var cardScreen = new FitScreen { id = "home-update-required", scene = BackNavigator.HomeScene, title = "UPDATE REQUIRED over home", fullBleed = false, stage = r => StageCard(r) };
        var chipScreen = new FitScreen { id = "home-update-chip", scene = BackNavigator.HomeScene, title = "Update available chip on home", fullBleed = false, stage = r => StageChip(r) };
        var inspect = ScreenFitRunner.Inspect;
        try
        {
            foreach (var d in FitDevices())
            {
                foreach (var screen in new[] { cardScreen, chipScreen })
                {
                    string png = !string.IsNullOrEmpty(sheet) && (d.id == "and-1080x2340-notch" || d.id == "iphone-16pm") ? Path.Combine(sheet, screen.id + "@" + d.id + ".png") : null;
                    chipRects.Clear();
                    ScreenFitRunner.Inspect = (rig, s) => Measure(rig, s);
                    var shot = ScreenFitRunner.Run(screen, d, png, 900);
                    if (ForceUpdateCard.Current != null) ForceUpdateCard.Current.Close();
                    ForceUpdateChip.CloseCurrent();
                    string tag = screen.id + " @ " + d.id;
                    if (shot.error != null) { Check(tag + ": staged (" + shot.error + ")", false); continue; }
                    int bad = 0;
                    foreach (var finding in shot.findings)
                    {
                        if (finding.waived || !LayoutKinds.Contains(finding.kind)) continue;
                        bool ours = finding.element.Contains(ForceUpdateCard.RootName) || finding.element.Contains(ForceUpdateChip.RootName);
                        if (!ours) continue;   // the home screen's own findings are its own suites'
                        bad++;
                        Check(tag + ": " + finding.kind + " " + finding.element + " " + finding.detail, false);
                    }
                    if (bad == 0) Check(tag + ": inside the safe area, finger-sized, no overlap, type readable", true);
                    foreach (var kv in chipRects) Check(tag + ": " + kv, kv.EndsWith(" ok"));
                }
            }
        }
        finally { ScreenFitRunner.Inspect = inspect; ForceUpdate.Instance = null; ClearPrefs(); }
    }

    static readonly List<string> chipRects = new List<string>();
    static readonly string[] ChipMustShow = { "and-1080x2340-notch", "and-1080x2400-gesture", "flip7-1080x2520", "iphone-se", "iphone-16pm", "ipad-pro" };

    static ForceUpdate fitService;

    static void StageCard(ScreenFitRig rig)
    {
        ClearPrefs();
        ScreenFitScreens.HomeBase(rig);
        fitService = Service(new FakeSource { answerNow = true, config = Cfg(Build + 1, Build + 1) }, platform: rig.device.ios ? Ios : Android);
        fitService.Check();
        var card = ForceUpdateCard.Show(fitService);
        rig.Sync();
        card.Refit();
        rig.Sync();
        // the home screen is behind the scrim: covered, not part of this screen
        rig.Ignore("MainMenuCanvas");
    }

    static void StageChip(ScreenFitRig rig)
    {
        ClearPrefs();
        ScreenFitScreens.HomeBase(rig);
        fitService = Service(new FakeSource { answerNow = true, config = Cfg(Build - 1, Build + 1) }, platform: rig.device.ios ? Ios : Android);
        fitService.Check();
        var chip = ForceUpdateChip.Show(fitService);
        rig.Sync();
        chip.Refit();
        rig.Sync();
    }

    static void Measure(ScreenFitRig rig, FitScreen screen)
    {
        if (screen.id == "home-update-required")
        {
            var card = ForceUpdateCard.Current;
            if (card == null) { chipRects.Add("card staged: missing"); return; }
            Rect frame = rig.PixelRect(card.Frame.rectTransform);
            bool inside = frame.xMin >= rig.device.Safe.xMin - 1f && frame.xMax <= rig.device.Safe.xMax + 1f && frame.yMin >= rig.device.Safe.yMin - 1f && frame.yMax <= rig.device.Safe.yMax + 1f;
            chipRects.Add("card frame " + R(frame) + " inside the safe area " + R(rig.device.Safe) + (inside ? " ok" : " FAIL"));
            Rect scrim = rig.PixelRect(card.Scrim.rectTransform);
            bool covers = scrim.xMin <= 1f && scrim.yMin <= 1f && scrim.xMax >= rig.device.w - 1f && scrim.yMax >= rig.device.h - 1f;
            chipRects.Add("scrim covers the whole screen " + R(scrim) + (covers ? " ok" : " FAIL"));
            return;
        }
        var chip = ForceUpdateChip.Current;
        if (chip == null) { chipRects.Add("chip staged: missing"); return; }
        // the chip is optional: on a screen with no free band it stays hidden; on the common phones it must show
        bool must = Array.IndexOf(ChipMustShow, rig.device.id) >= 0;
        if (!chip.Placed) { chipRects.Add("chip has no room and stays hidden" + (must ? " FAIL (it must fit here)" : " ok")); return; }
        chipRects.Add("chip placed (" + chip.Placement + ") ok");
        Rect box = rig.PixelRect(chip.Box);
        bool safe = box.xMin >= rig.device.Safe.xMin - 1f && box.xMax <= rig.device.Safe.xMax + 1f && box.yMin >= rig.device.Safe.yMin - 1f && box.yMax <= rig.device.Safe.yMax + 1f;
        chipRects.Add("chip " + R(box) + " inside the safe area" + (safe ? " ok" : " FAIL"));
        var title = GameObject.Find("menuTitle");
        var logo = title != null ? title.GetComponent<SpriteRenderer>() : null;
        if (logo != null)
        {
            Rect l = rig.TightPixelRect(logo);
            chipRects.Add("chip clears the PAUSE logo " + R(l) + (!box.Overlaps(l) ? " ok" : " FAIL"));
        }
        foreach (var t in rig.taps)
        {
            if (t.t != null && t.t.IsChildOf(chip.transform)) continue;
            if (box.Overlaps(t.rect)) chipRects.Add("chip clears " + t.name + " " + R(t.rect) + " FAIL");
        }
    }

    static string R(Rect r) { return "[" + r.xMin.ToString("F0") + ".." + r.xMax.ToString("F0") + " x " + r.yMin.ToString("F0") + ".." + r.yMax.ToString("F0") + "]"; }
}
