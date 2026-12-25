using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Shared plumbing for the batch-mode *Test suites.
//
// Every suite exposes `int Execute()` (returns its failure count) and keeps a
// `Run()` batch entry point that calls Exit() with it, so both of these work:
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod ShopTest.Run
//   Unity -batchmode -quit -projectPath Pause -executeMethod AllTests.RunAll
//
// Running many suites in one editor process means one suite's leftovers --
// the scene it opened, the PlayerPrefs it wrote, the game's many static
// fields (playerDied, pauseCounter, lifeCounter, ...) -- would otherwise leak
// into the next. Sandbox puts all of that back the way it found it.
public static class TestHarness
{
    // Set by AllTests.RunFast for its run only; always false otherwise.
    public static bool Fast;
    public static int SkippedSlow;

    // Wrap a long simulation / big render check: `if (TestHarness.Slow("...")) LongCheck();`
    // Runs it everywhere except AllTests.RunFast, which logs the skip.
    // Two lanes. Unset = GATE lane (the default run: exhaustive sweeps keep one
    // representative variant / device subset); PAUSE_TEST_FULL=1 = FULL lane
    // (every variant, every device, every seed: what a release gate runs).
    public static bool FullLane { get { return System.Environment.GetEnvironmentVariable("PAUSE_TEST_FULL") == "1"; } }

    // The variants of a world's backdrop an exhaustive sweep visits: 1..n in
    // the full lane, just variant 1 in the gate lane.
    public static int SweepVariants(int n) { return FullLane ? n : 1; }

    // Which worlds of a per-world simulation sweep run: all in the full lane,
    // every third (first, middle, last of seven) in the gate lane.
    public static bool SweepWorld(int w) { return FullLane || w % 3 == 0; }

    public static bool Slow(string what)
    {
        if (!Fast) return true;
        SkippedSlow++;
        Debug.Log("[FAST] skipped slow check: " + what);
        return false;
    }

    // ---- allocation meter -------------------------------------------------
    //
    // GC.Alloc's Value is elapsed nanoseconds, not bytes: short allocations can time as zero.
    // Stop the recorder to flush its final sample, then use the allocation EVENT COUNT to
    // distinguish a clean calling thread from unrelated worker traffic. The byte counter is
    // process-wide; nonzero readings can include concurrent allocations, so retries keep the
    // quietest sample. A zero requires zero allocation events on the measured thread.
    static long AllocatedBytesOnce(Action work, bool currentThreadOnly)
    {
        var options = Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame | Unity.Profiling.ProfilerRecorderOptions.StartImmediately;
        if (currentThreadOnly) options |= Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread;
        using var bytes = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", 1);
        using var events = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC.Alloc", 1, options);
        if (!bytes.Valid || !events.Valid) return -1;
        long before = bytes.CurrentValue;
        work();
        long allocated = bytes.CurrentValue - before;
        events.Stop();
        long count = events.Count > 0 ? events.GetSample(events.Count - 1).Count : -1;
        if (count < 0) return -1;
        return count == 0 ? 0 : Math.Max(1L, allocated);
    }

    // A callback is measured on its own thread by default; joined worker jobs can opt into
    // process-wide collection. Repeated samples filter concurrent byte-counter noise without
    // hiding real allocation events: any nonzero event count produces a nonzero result.
    const int NoiseRepeats = 4;
    // One measurement, no retries: for work that cannot be repeated (a frame of a sequence). -1: the meter is off.
    public static long AllocatedBytesSingle(Action work) { return AllocatedBytesOnce(work, true); }

    public static long AllocatedBytes(Action work, bool currentThreadOnly = true)
    {
        long best = AllocatedBytesOnce(work, currentThreadOnly);
        for (int i = 0; i < NoiseRepeats && best > 0; i++)
        {
            long again = AllocatedBytesOnce(work, currentThreadOnly);
            if (again < best) best = again;
        }
        return best;
    }

    // Fail closed if either real allocations go unseen or a clean callback appears to allocate.
    // Both the large control and smaller leak use the same scopes/retries as the runtime checks.
    public const int AllocControlCount = 100;
    const int ControlRepeat = 4, ControlAttempts = 5;
    // Publish every probe allocation so overwritten stores cannot be optimized away.
    static volatile object allocSink;

    public static bool AllocMeterWorks(out long controlBytes, bool currentThreadOnly = true)
    {
        Action control = () => { for (int i = 0; i < AllocControlCount * ControlRepeat; i++) allocSink = new byte[32]; };
        control();   // JIT + caches
        GC.Collect();
        controlBytes = 0;
        for (int attempt = 0; attempt < ControlAttempts; attempt++)
        {
            long b = AllocatedBytes(control, currentThreadOnly);
            if (b > controlBytes) controlBytes = b;
            if (controlBytes >= AllocControlCount * 8) break;
        }
        if (controlBytes < AllocControlCount * 8) return false;
        // A small real leak must remain visible through the same retry filter, even when its
        // GC.Alloc timing rounds to zero. The flushed event count makes that distinction.
        Action leak = () => { for (int i = 0; i < 64; i++) allocSink = new byte[64]; };
        Action clean = () => { };
        leak(); clean();
        long leakBytes = AllocatedBytes(leak, currentThreadOnly), cleanBytes = AllocatedBytes(clean, currentThreadOnly);
        if (leakBytes <= 0 || cleanBytes != 0)
            Debug.LogWarning("[ALLOC-CONTROL] leak=" + leakBytes + " clean=" + cleanBytes + " currentThread=" + currentThreadOnly);
        return leakBytes > 0 && cleanBytes == 0;
    }

    // ---- GPU memory --------------------------------------------------------
    //
    // A batch -executeMethod never ends an editor frame, and on Metal the
    // GPU side of every texture / buffer the game makes and destroys is only
    // given back once the commands that used it are submitted. Without that,
    // a suite that builds and drops art in a loop grows the editor's
    // IOAccelerator memory without bound (TitleScreenTrafficTest: 6.7 GB by
    // its end, all of it outside Unity's own allocators). GL.Flush() submits
    // them; it is cheap. Call it between cases and every FlushEvery steps of
    // a long simulation; the harness calls it on scene opens and suite ends.
    public const int FlushEvery = 600;
    public static void FlushGpu() { GL.Flush(); }

    // A PNG on disk decoded to its pixels (bottom row first, as Texture2D gives them). A missing file throws,
    // as File.ReadAllBytes does: the art tests that share this want that failure loud.
    public static Color32[] ReadPngPixels(string path, out int width, out int height)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(System.IO.File.ReadAllBytes(path));
        width = t.width; height = t.height;
        var px = t.GetPixels32();
        UnityEngine.Object.DestroyImmediate(t);
        return px;
    }

    // Two files hold the same bytes (false when either is missing).
    public static bool SameFileBytes(string first, string second)
    {
        if (!System.IO.File.Exists(first) || !System.IO.File.Exists(second)) return false;
        var x = System.IO.File.ReadAllBytes(first);
        var y = System.IO.File.ReadAllBytes(second);
        if (x.Length != y.Length) return false;
        for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return false;
        return true;
    }

    // Every suite starts from this UnityEngine.Random state (set by AllTests before each suite and by
    // the Sandbox constructor, which every suite uses), so a failure that depends on the random
    // stream reproduces on the next run. A suite that wants its own stream seeds after this
    // (many do: Random.InitState(<its seed>)); this only removes the "unseeded" case.
    public const int SuiteSeed = 20260101;

    // Marks every Atlas Log backdrop seen in play (the menus only offer unlocked ones: MenuBackdropSelection.Unlocked), for
    // suites that roll the menu backdrop across worlds. Callers run inside a Sandbox (it restores AtlasLog.PrefsKey).
    public static void SeeAllBackdrops()
    {
        var ids = new List<string>();
        foreach (var b in AtlasLogBackdrops.All) ids.Add(b.id);
        string had = PlayerPrefs.GetString(AtlasLog.PrefsKey, "");
        PlayerPrefs.SetString(AtlasLog.PrefsKey, (had.Length > 0 ? had + "," : "") + string.Join(",", ids));
        AtlasLog.Reload();
    }

    public static string StripComments(string src)
    {
        var sb = new System.Text.StringBuilder(src.Length);
        int i = 0, n = src.Length;
        while (i < n)
        {
            char c = src[i];
            if (c == '/' && i + 1 < n && src[i + 1] == '/') { while (i < n && src[i] != '\n') i++; continue; }
            if (c == '/' && i + 1 < n && src[i + 1] == '*')
            {
                i += 2;
                while (i + 1 < n && !(src[i] == '*' && src[i + 1] == '/')) i++;
                i = Math.Min(n, i + 2);
                continue;
            }
            if (c == '"' || c == '\'')
            {
                bool verbatim = c == '"' && i > 0 && src[i - 1] == '@';
                sb.Append(c); i++;
                while (i < n)
                {
                    char d = src[i];
                    sb.Append(d); i++;
                    if (!verbatim && d == '\\' && i < n) { sb.Append(src[i]); i++; continue; }
                    if (verbatim && d == '"' && i < n && src[i] == '"') { sb.Append(src[i]); i++; continue; }
                    if (d == c) break;
                }
                continue;
            }
            sb.Append(c); i++;
        }
        return sb.ToString();
    }

    // Batch entry: non-zero exit code on any failure so CI/scripts notice.
    public static void Exit(int failures)
    {
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    // `using var sandbox = new TestHarness.Sandbox();` at the top of Execute().
    public sealed class Sandbox : IDisposable
    {
        readonly Dictionary<string, object> prefs = new Dictionary<string, object>();
        readonly List<KeyValuePair<FieldInfo, object>> statics = new List<KeyValuePair<FieldInfo, object>>();
        readonly List<KeyValuePair<object, object[]>> collections = new List<KeyValuePair<object, object[]>>();
        readonly float timeScale;

        public Sandbox()
        {
            UnityEngine.Random.InitState(SuiteSeed);
            foreach (string key in PrefsKeys()) prefs[key] = ReadPref(key);
            foreach (var field in GameStaticFields())
            {
                object value;
                try { value = field.GetValue(null); }
                catch (Exception) { continue; /* type initializer threw; nothing to restore */ }

                // A readonly field can't be reassigned, but the collection it
                // holds can be put back. This matters for the static sprite
                // caches (shopingShips.runtimeSprites, ShipHullArt's caches):
                // the editor destroys their Sprite.Create()d entries when the
                // next scene opens, and a stale entry is never reloaded.
                if (field.IsInitOnly)
                {
                    if (value is IDictionary dict)
                    {
                        var entries = new object[dict.Count];
                        dict.CopyTo(entries, 0);
                        collections.Add(new KeyValuePair<object, object[]>(dict, entries));
                    }
                    else if (value is IList list)
                    {
                        var items = new object[list.Count];
                        list.CopyTo(items, 0);
                        collections.Add(new KeyValuePair<object, object[]>(list, items));
                    }
                    continue;
                }
                statics.Add(new KeyValuePair<FieldInfo, object>(field, value));
            }
            timeScale = Time.timeScale;
            KeepRuntimeArt(true);
            // Elites carry double hearts in the game (EliteDef.HealthScale); the suites written for the authored counts run at 1:
            // ToughEnemiesTest (and any suite about the doubling) sets the override back to 0 for itself.
            EliteDef.ScaleOverride = 1;
            // Bosses carry four times health in the game (BossConfig.WorldHealthScale); the suites written for one hit = one heart run at 1
            // (restored on Dispose with every other static). BossHealthScaleTest puts the shipped 4 back for itself.
            BossConfig.HealthScaleOverride = 1f;
            // Heart tiers (HeartTiers.cs): every suite starts at power 0 and not in a live run, so no boss, enemy or elite carries a blue / crystal bar and
            // no hazard scales unless the suite asks (HeartTiersTest and EnemyThreatTest set their own power and put it back).
            PlayerPower.Override = 0f; HeartTierRun.Live = false; HeartTierRun.ForceTier = -1;
            DockGrade.Strict = false;      // suites place any dock kind anywhere; DockAuditTest turns the game's dock rules on

            // Start every suite with developer mode off. The editor shares
            // PlayerPrefs with the Mac player, where a developer build turns
            // it on by default; suites that test it turn it on themselves,
            // and with it already on, its on -> off restore (the snapshot it
            // takes only on an off -> on change) replays a stale snapshot.
            // Written raw, not via SetEnabled, so nothing is restored here;
            // the key itself is put back on Dispose like every other pref.
            PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
            // ... and with no developer FEATURE FLAGS override (the editor's own prefs may hold some; put back on Dispose).
            FeatureFlags.ClearForTests();
            // ... and with neither developer rush switched on (BOSS RUSH / DESCENT RUSH are saved prefs: the editor's own
            // could make a suite's boss or pass jump; put back on Dispose).
            PlayerPrefs.DeleteKey(BossDev.RushKey);
            PlayerPrefs.DeleteKey(DescentDev.RushKey);
            // The pull-back ultimate (1.3.0): the suites written for the ultimate that fires itself, and for the one-lesson
            // cold open, run as they always have (AUTO, no second lesson). PullBack*Test set their own; both statics are
            // put back on Dispose like every other.
            UltimateSettings.Forced = UltimateMode.Auto;
            ColdOpen.PullLessonOverride = false;
            ColdOpen.SkipOverride = true;     // (SKIP on, as before; ColdOpenTest checks the first launch's no-skip itself)
            TriggerLesson.Override = false;   // (the update's pull-only lesson: PullBackUltimateTest / ColdOpen*Test set their own)
            // Dust level-ups (1.5.0, ON by default): the suites written for the economy before it -- star trails, the flight
            // trickle, random upgrade coins and drone drops, no level bar, no pick screen, the 74 achievements, the level-up
            // hint counted as seen -- run on the old rules whatever the default says. DustLevelUpTest, FeatureFlagsTest,
            // AchievementCatalogTest and FirstTimeHintsTest check the default (on) themselves; RunLevel.ForceForTests wins
            // over this pin. Put back on Dispose like every other static.
            RunLevel.ForceOffForTests = true;
            // ... and level-ups and chests stop the flight as before: UpgradeQueueTest turns the queue on itself
            UpgradeQueue.ForceOffForTests = true;
            // ... with no boss slow motion left running by an earlier suite (it would take the clock from moveBackGround)
            BossSlowMo.Reset();
            PlayerPrefs.DeleteKey(UpgradeQueue.PrefKey);
            RandomMode.InRun = false;
            PlayerPrefs.DeleteKey(RandomMode.Key);

            // Every ship starts in its stock skin: suites that check
            // the hull art read the stock sheet's source pixels, and a skin
            // equipped in the Mac player would otherwise show up here. (Put
            // back on Dispose with the other prefs.)
            for (int id = 0; id <= shopingShips.RosterTotal; id++)
            {
                PlayerPrefs.DeleteKey(ShipSkins.EquippedKey(id));
                PlayerPrefs.DeleteKey(ShipSkins.DeveloperEquippedKey(id));
            }
            ShipSkins.ClearPreview();

            // And with no colours bought, so every ship's weapon starts at
            // level 0 (ShipWeaponUpgrades) whatever the Mac player bought.
            for (int id = 0; id <= shopingShips.RosterTotal; id++)
                for (int n = 1; n < ShipSkins.PerShip; n++)
                    PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(id, n));
            // ... and no limit-break steps (they are part of what a save spent: Season2Migration.SpentOf).
            for (int id = 0; id <= shopingShips.RosterTotal; id++)
            {
                PlayerPrefs.DeleteKey(ShipLimitBreak.HeartsKey(id));
                PlayerPrefs.DeleteKey(ShipLimitBreak.DronesKey(id));
            }
        }

        public void Dispose()
        {
            DockGrade.Strict = true;
            EliteDef.ScaleOverride = 0;
            // the Pause Line's flash survives a scene change (HideAndDontSave), so it would show in the next suite's captures
            if (PauseLine.Slash != null) UnityEngine.Object.DestroyImmediate(PauseLine.Slash.gameObject);
            // Drop whatever scene the suite opened or dirtied (never saved).
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            KeepRuntimeArt(false);

            foreach (var pair in statics)
            {
                try { pair.Key.SetValue(null, pair.Value); }
                catch (Exception) { }
            }
            foreach (var pair in collections)
            {
                try
                {
                    if (pair.Key is IDictionary dict)
                    {
                        dict.Clear();
                        foreach (DictionaryEntry e in pair.Value) dict[e.Key] = e.Value;
                    }
                    else if (pair.Key is IList list && list.IsFixedSize)
                    {
                        for (int i = 0; i < pair.Value.Length; i++) list[i] = pair.Value[i];
                    }
                    else if (pair.Key is IList growable)
                    {
                        growable.Clear();
                        foreach (var item in pair.Value) growable.Add(item);
                    }
                }
                catch (Exception) { }
            }
            Time.timeScale = timeScale;

            foreach (var pair in prefs)
            {
                if (pair.Value == null) PlayerPrefs.DeleteKey(pair.Key);
                else if (pair.Value is string s) PlayerPrefs.SetString(pair.Key, s);
                else if (pair.Value is int i) PlayerPrefs.SetInt(pair.Key, i);
                else PlayerPrefs.SetFloat(pair.Key, (float)pair.Value);
            }
            PlayerPrefs.Save();

            // Free what the suite made. Released art is only unloadable, not unloaded: left alive it was re-kept by the
            // next suite's first scene swap and so on to the end of the run. Now that the suite's statics are put back,
            // nothing of it is referenced.
            if (keepDepth == 0) EditorUtility.UnloadUnusedAssetsImmediate(true);
            FlushGpu();
        }
    }

    // `target.SendMessage(method)` for per-frame loops. In edit mode every
    // SendMessage logs a "ShouldRunBehaviour()" assertion before it calls the
    // method; at 100k+ frames those log lines (each with a stack trace
    // unless AllTests turned traces off) were most of a suite's time. This calls the very
    // same methods directly. It only takes the fast path when the outcome is
    // unambiguous -- an active object whose receivers are all enabled, with
    // one parameterless, non-coroutine `method` each -- and otherwise is
    // SendMessage itself. As with SendMessage, an exception in a receiver is
    // logged, not thrown.
    public static void Send(Component target, string method)
    {
        if (target == null || !target.gameObject.activeInHierarchy) { target.SendMessage(method); return; }
        var receivers = target.GetComponents<MonoBehaviour>();
        var calls = new List<KeyValuePair<MonoBehaviour, MethodInfo>>(receivers.Length);
        foreach (var mb in receivers)
        {
            if (mb == null) continue;
            if (!Receiver(mb.GetType(), method, out MethodInfo m) || (m != null && !mb.enabled))
            {
                target.SendMessage(method);
                return;
            }
            if (m != null) calls.Add(new KeyValuePair<MonoBehaviour, MethodInfo>(mb, m));
        }
        if (calls.Count == 0) { target.SendMessage(method); return; }
        foreach (var call in calls)
        {
            try { call.Value.Invoke(call.Key, null); }
            catch (TargetInvocationException e) { Debug.LogException(e.InnerException ?? e, call.Key); }
        }
    }

    static readonly Dictionary<(Type, string), MethodInfo> receiverCache = new Dictionary<(Type, string), MethodInfo>();
    static readonly HashSet<(Type, string)> ambiguous = new HashSet<(Type, string)>();

    // The method SendMessage would call on a `type` (null if none); false if
    // only SendMessage itself can say (overloads, parameters, coroutines).
    static bool Receiver(Type type, string method, out MethodInfo found)
    {
        var key = (type, method);
        if (ambiguous.Contains(key)) { found = null; return false; }
        if (receiverCache.TryGetValue(key, out found)) return true;
        found = null;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        for (var t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
        {
            var named = Array.FindAll(t.GetMethods(flags), m => m.Name == method);
            if (named.Length == 0) continue;
            var m0 = named[0];
            if (named.Length > 1 || m0.GetParameters().Length != 0 || m0.ReturnType != typeof(void) ||
                m0.IsGenericMethodDefinition)
            {
                ambiguous.Add(key);
                return false;
            }
            found = m0;
            break;
        }
        receiverCache[key] = found;
        return true;
    }

    // Every editor scene swap (NewScene / OpenScene) unloads "unused" assets, including the sprites and textures the
    // game builds at runtime (Sprite.Create / new Texture2D) and caches in statics: the caches then hold dead entries
    // and rebuild them, which is expensive in the editor (ETC2 textures; Sprite.Create's tight outline decodes the whole
    // atlas on the CPU). So, inside a Sandbox, runtime-made sprites/textures survive scene swaps like they do in the
    // game; when the Sandbox ends they become unloadable again, so suites still don't share them.
    static int keepDepth;
    static readonly List<UnityEngine.Object> kept = new List<UnityEngine.Object>();

    static void KeepRuntimeArt(bool begin)
    {
        if (begin)
        {
            if (keepDepth++ == 0)
            {
                EditorSceneManager.sceneClosing += OnSceneClosing;
                EditorSceneManager.sceneOpening += OnSceneOpening;
                EditorSceneManager.sceneOpened += OnSceneOpened;
                opensSincePrune = 0;
            }
            return;
        }
        if (keepDepth == 0 || --keepDepth > 0) return;
        EditorSceneManager.sceneClosing -= OnSceneClosing;
        EditorSceneManager.sceneOpening -= OnSceneOpening;
        EditorSceneManager.sceneOpened -= OnSceneOpened;
        foreach (var o in kept)
            if (o != null) o.hideFlags &= ~HideFlags.DontSave;
        kept.Clear();
    }

    // AllTests: slice the shared FX atlases once for the whole run instead
    // of once per suite. ShipFxArt's sheets are 480 Sprite.Create()s over
    // two ETC2 atlases (~4.4s); a dozen suites that build a ship each paid
    // it. They depend on nothing but the imported textures, so every suite
    // gets the same sprites it would have sliced itself -- each Sandbox
    // snapshots the warm cache and puts it back. Released by EndRun.
    static readonly List<UnityEngine.Object> runKept = new List<UnityEngine.Object>();

    public static void BeginRun()
    {
        ShipFxArt.AttackLoop(ShipId.Starter, 0);
        ShipFxArt.MeterFill(ShipId.Starter, 0);
        foreach (var o in Resources.FindObjectsOfTypeAll<Sprite>())
        {
            if ((o.hideFlags & HideFlags.DontSave) != 0 || EditorUtility.IsPersistent(o)) continue;
            o.hideFlags |= HideFlags.DontSave;
            runKept.Add(o);
        }
    }

    public static void EndRun()
    {
        foreach (var o in runKept)
            if (o != null) o.hideFlags &= ~HideFlags.DontSave;
        runKept.Clear();
    }

    static void OnSceneClosing(UnityEngine.SceneManagement.Scene scene, bool removing) { KeepNow(); }
    static void OnSceneOpening(string path, OpenSceneMode mode) { KeepNow(); }

    // KeepNow keeps everything runtime-made, also the art that only the
    // closing scene's objects used (a Portal's ring, a label's texture, ...),
    // so a suite that opens a scene per case piles up a copy per case
    // (ScreenFitTest: ~75 textures, ~40 MB, per scene). Every few opens, once
    // the old scene is gone, let go of all of it and unload what nothing
    // references -- managed references count as roots, so the statics'
    // caches survive -- then keep the survivors again.
    const int PruneEvery = 4;
    static int opensSincePrune;

    static void OnSceneOpened(UnityEngine.SceneManagement.Scene scene, OpenSceneMode mode)
    {
        FlushGpu();
        if (++opensSincePrune < PruneEvery) return;
        opensSincePrune = 0;
        foreach (var o in kept)
            if (o != null) o.hideFlags &= ~HideFlags.DontSave;
        kept.Clear();
        EditorUtility.UnloadUnusedAssetsImmediate(true);
        KeepNow();
    }

    static void KeepNow()
    {
        Keep(Resources.FindObjectsOfTypeAll<Sprite>());
        Keep(Resources.FindObjectsOfTypeAll<Texture2D>());
    }

    static void Keep(UnityEngine.Object[] objects)
    {
        foreach (var o in objects)
        {
            if ((o.hideFlags & HideFlags.DontSave) != 0) continue;
            if (EditorUtility.IsPersistent(o)) continue;   // an asset: reloads from disk anyway
            o.hideFlags |= HideFlags.DontSave;
            kept.Add(o);
        }
    }

    // The keys a Sandbox saves and puts back (tests check a new key is covered).
    public static List<string> SandboxKeys() { return new List<string>(PrefsKeys()); }

    // Every PlayerPrefs key the game writes that a suite can reach, directly
    // or through component Start()s (shop, WorldManager, DeveloperUnlocks).
    static IEnumerable<string> PrefsKeys()
    {
        var keys = new List<string>
        {
            "spawnShip", "HasDoneTut", "PlayerCurrecny", "HighestSpeed", RunScore.BestScoreKey,
            WorldManager.PrefsCurrentWorld, WorldManager.PrefsHighestWorld,
            DeveloperUnlocks.EnabledKey, DeveloperUnlocks.SelectedWorldKey, LeaderboardService.BoundPlayerKey,
            DeveloperUnlocks.ChoiceBuildKey, PlayerStartWorld.Key, PlayerStartWorld.HintKey, SoundSettings.Key, SoundSettings.SfxOnKey, SoundSettings.MusicOnKey, SoundSettings.SfxVolumeKey, SoundSettings.MusicVolumeKey,
            AtlasLog.PrefsKey, AtlasLog.NewKey, AtlasLog.AckKey, AtlasLog.PaidKey, AtlasLog.BackPaidKey, AtlasLog.SongMarksKey, DamageLog.KilledKey, DamageLog.HurtKey, KillCamArchive.PrefsKey,
            FusionDiscoveryStore.PrefsKey, FusionDiscoveryStore.UnseenKey, DroneDiscoveryStore.PrefsKey, DroneDiscoveryStore.UnseenKey,
            BossDev.RushKey, DescentDev.RushKey, UpgradeQueue.PrefKey,
        };
        for (int i = 0; i <= shopingShips.RosterTotal; i++) keys.Add("boughtship" + i);

        // Hull skins: equipped index, ownership, and developer-mode equips.
        for (int i = 0; i <= shopingShips.RosterTotal; i++)
        {
            keys.Add(ShipSkins.EquippedKey(i));
            keys.Add(ShipSkins.DeveloperEquippedKey(i));
            for (int n = 0; n < ShipSkins.PerShip; n++) keys.Add(ShipSkins.OwnedKey(i, n));
        }
        // Limit-break steps bought per ship (ShipLimitBreak).
        for (int i = 0; i <= shopingShips.RosterTotal; i++) { keys.Add(ShipLimitBreak.HeartsKey(i)); keys.Add(ShipLimitBreak.DronesKey(i)); }
        // ...and the one-time "NEW: LIMIT BREAK" callout (LimitBreakCue).
        keys.Add(LimitBreakCue.CalloutSeenKey);

        // Achievement state (unlocked / claimed / counters / store marks / schema) and the legacy counts it migrates from.
        keys.AddRange(AchievementStore.AllKeys());
        keys.AddRange(AchievementMigration.LegacyKeys());

        // Account cloud-save bookkeeping.
        keys.Add(CloudSync.LastAccountKey);
        keys.Add(CloudSync.LocalSavedAtKey);
        keys.Add(CloudSync.LocalHashKey);
        keys.Add(CloudSync.BackupsKey);
        keys.Add(AccountLink.DisconnectedKey);
        keys.Add(AccountLink.HintShownKey);

        // Leaderboard queue (device-local).
        keys.Add(LeaderboardService.PendingKey);
        keys.Add(LeaderboardService.SubmittedKey);
        keys.Add(LeaderboardService.NormalBestKey);
        keys.Add(LeaderboardService.BoostedBestKey);
        keys.AddRange(Boosters.AllKeys);
        keys.AddRange(UltimateSettings.AllKeys);
        keys.Add(RandomMode.Key);
        keys.Add("randomUpgrades");        // (the old setting's saved fields: the mode's test writes them)
        keys.Add("randomUpgradesStage");
        keys.AddRange(PullBackHint.AllKeys);
        keys.AddRange(FirstTimeHints.AllKeys());   // every first-time hint's bit (MarkSeen writes the file at once)
        keys.Add(FirstFlightRamp.PrefsKey);
        keys.Add(TriggerLesson.DoneKey);   // the update's pull-back lesson (synced)
        // Leaderboard season stamp and the scoring-format reset (its flag and the route bests it clears).
        keys.Add(LeaderboardService.SeasonKey);
        keys.Add(NewBestReset.FlagKey);
        keys.AddRange(NewBestReset.Keys());
        keys.Add(SharedLeaderboardService.LegacySeasonFilterKey);
        keys.Add(SharedLeaderboardService.DeleteOwedKey);   // DELETE MY DATA owed: a suite must never leave the editor's own save owing one
        keys.Add(SharedLeaderboardService.LegacyDeleteOwedKey);
        keys.Add(SharedLeaderboardService.SharedDeviceKey);
        keys.Add(SharedLeaderboardService.SharingKey + ".uid-local");
        keys.Add(SharedLeaderboardService.SharingKey + ".uid-second");
        // The Remove Ads entitlement: a suite that grants it must not leave later suites ad-free.
        keys.Add(AdFree.Key);
        // The real-money dust ledger (IapDustLedger) and the dust packs' unconsumed tokens.
        keys.Add(IapDustLedger.PurchasesKey);
        keys.Add(IapDustLedger.ResetSeasonKey);
        keys.Add(SupportPurchase.GrantedKey);
        // The dust offer's bonus marks and pacing (DustOfferBonus, DustOffer), and the shared offers switch.
        keys.Add(DustOfferBonus.ArmKey);
        keys.Add(DustOfferBonus.PaidKey);
        keys.Add(DustOfferBonus.PromisedKey);
        keys.Add(DustOffer.LastShownKey);
        keys.Add(DustOffer.DeclinesKey);
        keys.Add(UpgradeOfferStore.EnabledKey);
        // Season 2 markers, the pending message and the pre-migration backup (Season2Migration).
        keys.AddRange(Season2Migration.AllKeys);
        // Planet skips (PlanetSkip: the orbit slingshot's masks, first-skip flag and count).
        keys.AddRange(PlanetSkip.AllKeys);
        // Developer FEATURE FLAGS overrides (and the retired flags' leftover keys, which the sweep deletes).
        keys.AddRange(FeatureFlags.AllKeys);
        keys.AddRange(FeatureFlags.RetiredKeys);

        // DeveloperUnlocks keeps its own backup copies of the progress keys.
        var backed = new List<string>
        {
            "HasDoneTut", WorldManager.PrefsHighestWorld, WorldManager.PrefsCurrentWorld,
        };
        for (int i = 0; i <= shopingShips.RosterTotal; i++) backed.Add("boughtship" + i);
        foreach (string k in backed)
        {
            keys.Add("developerBackup_" + k);
            keys.Add("developerBackup_" + k + "_exists");
        }
        return keys;
    }

    // PlayerPrefs has no type query; a typed getter returns the default for a
    // key stored as another type, so probe with impossible defaults.
    static object ReadPref(string key)
    {
        if (!PlayerPrefs.HasKey(key)) return null;
        const string probe = "\u0001~unset~";
        string s = PlayerPrefs.GetString(key, probe);
        if (s != probe) return s;
        int i = PlayerPrefs.GetInt(key, int.MinValue);
        if (i != int.MinValue) return i;
        return PlayerPrefs.GetFloat(key);
    }

    // Statics of the game's own scripts (Assembly-CSharp), not Unity's or the
    // editor tests'.
    static IEnumerable<FieldInfo> GameStaticFields()
    {
        var gameAssembly = typeof(shopingShips).Assembly;
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public |
                                   BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        foreach (var type in gameAssembly.GetTypes())
        {
            if (type.ContainsGenericParameters) continue;
            foreach (var field in type.GetFields(flags))
            {
                if (field.IsLiteral) continue;
                yield return field;
            }
        }
    }
}
