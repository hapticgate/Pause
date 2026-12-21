#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

// The Play-mode half of ShipPreviewCapture: in-game preview clips of every player ship's ULTIMATE (stock and fully upgraded)
// and SECRET POWER, flown by the ship's own hull in the real gameS1 (Space, level 1). Headless: the main camera renders into a
// fixed-size RenderTexture (no Game view, no overlay UI, so no HUD), the frames are piped to ffmpeg as raw RGB.
//   clip kinds: "stock"  (ultimate, no hull colours owned: weapon level 0)
//               "full"   (ultimate, every colour owned and the top colourway on the hull: ShipWeaponUpgrades.MaxLevel)
//               "power"  (the secret power, its trigger set up in the scene)
// Targets are real enemies with their movers and brains switched off, parked or driven here, so the clip is repeatable.
public partial class ShipPreviewRunner : MonoBehaviour
{
    public const int W = 720, H = 1008;           // 5:7, the 400x560 review aspect
    public const int CaptureRate = 60, Every = 2; // 30 fps clips
    public const float UltSeconds = 6f, PowerSeconds = 5f;

    class Dummy { public GameObject go; public ClearTarget ct; public Vector2 vel; public bool early; }

    string outDir, ffmpegPath;
    RenderTexture rt;
    Texture2D readTex;
    IDisposable screenScope;
    float homeY, shipX, zoomBase;
    // the same camera for every clip: the game's own framing, tightened so the hull and its effects read on a phone
    // v2: ultimates 1.63 (v1 1.3 + 25%), powers 2.0 (the faint ones read at phone scale); consistent per kind
    public const float UltZoom = 1.63f, PowerZoom = 2.0f;
    float zoom = UltZoom;
    bool camFollow;
    GameObject[] hideRoots;
    bool upkeep, sweep, lockHearts = true;
    readonly List<Dummy> dummies = new List<Dummy>();
    readonly HashSet<GameObject> mine = new HashSet<GameObject>();
    readonly StringBuilder manifest = new StringBuilder();
    movePlayer ship;
    ShipPowerController ctl;
    Process ff;
    Stream ffIn;

    public const string IsolatedProduct = "Pause-shipPreview", FailKey = "shipPreview.exit";
    public static readonly string[] Kinds = { "stock", "full", "power" };

    public static string ClipName(int id, string kind)
    {
        return (kind == "power" ? "power-" : "ult-") + ShipId.KeyOf(id) + (kind == "power" ? "" : "-" + kind);
    }

    // How long a clip records: 6 s for an ultimate, 5 s for a power; a held attack is recorded through its whole burn
    // (Ligher's blowtorch: 5 s stock, 7.5 s upgraded, plus the 1.6 s lead-in); the Gold Warden's crown plays two other ships' ultimates (a held flame or a nuke among them), so it is recorded for CrownSeconds.
    public static float ClipSeconds(int id, string kind)
    {
        if (kind == "power") return PowerSeconds;
        var l = ShipWeaponUpgrades.LoadoutAt(id, kind == "full" ? ShipWeaponUpgrades.MaxLevel : 0);
        if (l.attack == ShipAttack.Blowtorch) return Mathf.Max(UltSeconds, LeadIn + l.duration + .7f);
        if (l.attack == ShipAttack.CrownOfWardens) return CrownSeconds;
        return UltSeconds;
    }
    public const float LeadIn = 1.6f;
    public const float CrownSeconds = 8f;

    static int ExpectedFrames(float seconds) { return (Mathf.RoundToInt(seconds * CaptureRate) + Every - 1) / Every; }

    // Validates SHIPPREVIEW_SHIPS (ids, default all), SHIPPREVIEW_KINDS (stock,full,power; default all) and SHIPPREVIEW_OUT
    // (an absolute path: the wrapper always passes one). False with a message when anything is wrong: nothing is recorded.
    public static bool ParseJobs(out List<int> ids, out List<string> kinds, out string outDir, out string error)
    {
        ids = new List<int>(); kinds = new List<string>(); error = null;
        outDir = Environment.GetEnvironmentVariable("SHIPPREVIEW_OUT");
        if (string.IsNullOrEmpty(outDir) || !Path.IsPathRooted(outDir)) { error = "SHIPPREVIEW_OUT must be an absolute path (use scripts/ship-preview-capture.sh)"; return false; }
        string ships = Environment.GetEnvironmentVariable("SHIPPREVIEW_SHIPS");
        if (string.IsNullOrWhiteSpace(ships)) foreach (int id in ShipId.All) ids.Add(id);
        else
            foreach (var tok in ships.Split(','))
            {
                int id;
                if (!int.TryParse(tok.Trim(), out id) || !ShipId.IsValid(id)) { error = "SHIPPREVIEW_SHIPS: bad ship id '" + tok + "'"; return false; }
                if (!ids.Contains(id)) ids.Add(id);
            }
        string ks = Environment.GetEnvironmentVariable("SHIPPREVIEW_KINDS");
        if (string.IsNullOrWhiteSpace(ks)) kinds.AddRange(Kinds);
        else
            foreach (var tok in ks.Split(','))
            {
                string k = tok.Trim();
                if (Array.IndexOf(Kinds, k) < 0) { error = "SHIPPREVIEW_KINDS: unknown kind '" + tok + "' (stock, full, power)"; return false; }
                if (!kinds.Contains(k)) kinds.Add(k);
            }
        return true;
    }

    public void Begin()
    {
        Application.runInBackground = true;
        ffmpegPath = Environment.GetEnvironmentVariable("FFMPEG");
        if (string.IsNullOrEmpty(ffmpegPath)) ffmpegPath = File.Exists("/opt/homebrew/bin/ffmpeg") ? "/opt/homebrew/bin/ffmpeg" : "ffmpeg";
        StartCoroutine(Run());
    }

    void Finish(int code)
    {
        UnityEditor.SessionState.SetInt(FailKey, code);
        UltimateSettings.Forced = null;
        Time.captureFramerate = 0;
        TouchInput.PressedOverride = null;
        TouchInput.PositionOverride = null;
        if (screenScope != null) screenScope.Dispose();
        Debug.Log("[SHIPPREVIEW] job finished, exit " + code);
        UnityEditor.EditorApplication.isPlaying = false;
    }

    // ---- the job list --------------------------------------------------------------------------------------------
    IEnumerator Run()
    {
        yield return null;
        int failures = 0;
        var it = RunInner(f => failures += f);
        while (true)
        {
            object cur;
            try { if (!it.MoveNext()) break; cur = it.Current; }
            catch (Exception e) { Debug.LogError("[SHIPPREVIEW] job failed: " + e); failures++; AbortFfmpeg(); break; }
            yield return cur;
        }
        Finish(failures > 0 ? 1 : 0);
    }

    IEnumerator RunInner(Action<int> addFailure)
    {
        List<int> ids; List<string> kindList; string err;
        if (!ParseJobs(out ids, out kindList, out outDir, out err)) { Debug.LogError("[SHIPPREVIEW] " + err); addFailure(1); yield break; }
        if (!Application.productName.StartsWith(IsolatedProduct)) { Debug.LogError("[SHIPPREVIEW] not the isolated capture profile (product '" + Application.productName + "'): run scripts/ship-preview-capture.sh"); addFailure(1); yield break; }
        Directory.CreateDirectory(outDir);
        rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        readTex = new Texture2D(W, H, TextureFormat.RGB24, false);
        frameBuf = new byte[W * H * 3];
        screenScope = ScreenInfo.Override(W, H, new Rect(0, 0, W, H));
        UnityEditor.EditorUtility.audioMasterMute = true;
        UltimateSettings.Forced = UltimateMode.Auto;
        PlayerPrefs.SetString(ColdOpen.DoneKey, "true");
        PlayerPrefs.SetString("HasDoneTut", "true");
        foreach (HintId id in Enum.GetValues(typeof(HintId))) FirstTimeHints.MarkSeen(id);
        PlayerPrefs.SetInt(TriggerLesson.DoneKey, 1);
        PlayerPrefs.DeleteKey(FirstFlightRamp.PrefsKey);
        Season2Migration.PopupShown();
        bool skip = Environment.GetEnvironmentVariable("SHIPPREVIEW_SKIP_EXISTING") == "1";
        var requested = new List<string>();
        string rosterCats = Environment.GetEnvironmentVariable("SHIPPREVIEW_ROSTER");
        if (!string.IsNullOrWhiteSpace(rosterCats))
        {
            var rit = RosterJobs(rosterCats, skip, requested, addFailure);
            while (true)
            {
                object cur;
                try { if (!rit.MoveNext()) break; cur = rit.Current; }
                catch (Exception e) { Debug.LogError("[SHIPPREVIEW] roster job failed: " + e); addFailure(1); AbortFfmpeg(); break; }
                yield return cur;
            }
            File.WriteAllText(Path.Combine(outDir, "requested.txt"), string.Join("\n", requested) + "\n");
            yield break;
        }

        foreach (int id in ids)
            foreach (string kind in kindList)
            {
                string name = ClipName(id, kind);
                string master = Path.Combine(outDir, name + ".master.mp4");
                float secs = ClipSeconds(id, kind);
                if (skip && ValidMaster(master, secs)) { Debug.Log("[SHIPPREVIEW] skip (valid master) " + name); requested.Add(name); continue; }
                if (File.Exists(master)) File.Delete(master);   // a failed clip never leaves yesterday's file behind
                clipOk = false;
                var it = OneClip(id, kind, name, master, secs);
                while (true)
                {
                    object cur;
                    try { if (!it.MoveNext()) break; cur = it.Current; }
                    catch (Exception e) { Debug.LogError("[SHIPPREVIEW] " + name + " failed: " + e); clipOk = false; AbortFfmpeg(); break; }
                    yield return cur;
                }
                Debug.Log("[SHIPPREVIEW] clip " + name + " ok=" + clipOk);
                if (clipOk) requested.Add(name); else addFailure(1);
            }
        File.WriteAllText(Path.Combine(outDir, "captured-" + DateTime.Now.ToString("HHmmss") + ".jsonl"), manifest.ToString());
        File.WriteAllText(Path.Combine(outDir, "requested.txt"), string.Join("\n", requested) + "\n");
    }

    bool clipOk;
    byte[] frameBuf;

    // ---- one clip ------------------------------------------------------------------------------------------------
    IEnumerator OneClip(int id, string kind, string name, string master, float len)
    {
        Debug.Log("[SHIPPREVIEW] === " + name);
        Time.captureFramerate = 0;
        upkeep = false; sweep = false; lockHearts = true;
        BossEncounter.ResetRun();
        BossEncounter.ForgetDone();
        Time.timeScale = 1f;
        bool full = kind == "full", power = kind == "power";
        // the capture profile is disposable (its own PlayerPrefs domain): set exactly this variant's ownership and colourway,
        // BEFORE the level loads, with developer mode off so only these real keys count
        DeveloperUnlocks.SetEnabled(false);
        foreach (int sid in ShipId.All)
        {
            for (int s = 1; s < ShipSkins.PerShip; s++) PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(sid, s));
            PlayerPrefs.DeleteKey(ShipSkins.EquippedKey(sid));
            PlayerPrefs.DeleteKey(ShipSkins.DeveloperEquippedKey(sid));
        }
        PlayerPrefs.SetString(ShipId.OwnedKey(id), "True");
        // the Gold Warden's crown chains the ultimates of the ships OWNED: own a handful so the chain shows several
        if (ShipLoadoutTable.For(id).attack == ShipAttack.CrownOfWardens)
            foreach (string guest in new[] { "NeonComet", "VoltViper", "SolarFang", "IonLancer", "Ninja" })
                foreach (int gid in ShipId.All) if (ShipId.KeyOf(gid) == guest) PlayerPrefs.SetString(ShipId.OwnedKey(gid), "True");
        PlayerPrefs.SetInt(ShipId.SelectedKey, id);
        if (full)
        {
            for (int s = 1; s < ShipSkins.PerShip; s++) PlayerPrefs.SetInt(ShipSkins.OwnedKey(id, s), 1);
            PlayerPrefs.SetInt(ShipSkins.EquippedKey(id), ShipSkins.PerShip - 1);
        }
        PlayerPrefs.Save();
        TouchInput.PressedOverride = () => true;
        TouchInput.PositionOverride = Finger;
        homeY = -4f;
        dummies.Clear(); mine.Clear();
        zoomBase = 0f; camFollow = false; hideRoots = null;
        zoom = power ? PowerZoom : UltZoom;
        UnityEngine.Random.InitState(20261219);   // the same seed for every clip
        SceneManager.LoadScene("gameS1");
        yield return null; yield return null;
        float t = 0f;
        while ((WorldManager.Instance == null || WorldManager.CurrentIndex != 0) && t < 20f) { t += Time.unscaledDeltaTime; yield return null; }
        for (int i = 0; i < 30; i++) yield return null;
        t = 0f;
        while (WorldEntry.Active && t < 45f) { t += Time.unscaledDeltaTime; yield return null; }
        { var mc = Camera.main; if (mc != null) zoomBase = mc.orthographicSize; }
        homeY = CameraFit.ViewBottom + 3.0f;
        for (int i = 0; i < 20; i++) yield return null;
        UnityEngine.Random.InitState(20261219 + id);
        if (spawnGoodStuff.Current != null) spawnGoodStuff.Current.enabled = false;
        DeathCombo.Enabled = false;
        var flow = GameObject.Find("~AdaptiveFlowOverlay"); if (flow != null) flow.SetActive(false);
        foreach (var p in FindObjectsByType<DroneCorePickup>(FindObjectsSortMode.None)) Destroy(p.gameObject);
        collisionDetection.lifeCounter = 0;
        // no squad in a ship clip (the signature drone and the start picks would open PAUSED! and freeze the run): the ult and the power only
        ShotAtoms.BeginRun(1);
        starterLit.GetSetMethod(true).Invoke(null, new object[] { true });
        Time.timeScale = 1f;
        upkeep = true;
        for (int i = 0; i < 60; i++) yield return null;   // the hull settles on its finger
        ship = FindFirstObjectByType<movePlayer>();
        ctl = ShipPowerController.Instance;
        if (ship == null || ctl == null) throw new InvalidOperationException("no ship/controller");
        // the clip must show the requested ship at the requested level
        int hull = ShipId.Of(ship.gameObject, -1);
        int wantLevel = full ? ShipWeaponUpgrades.MaxLevel : 0, wantSkin = full ? ShipSkins.PerShip - 1 : ShipSkins.Stock;
        if (hull != id) throw new InvalidOperationException("flying hull is ship " + hull + ", wanted " + id);
        if (ctl.WeaponLevel != wantLevel) throw new InvalidOperationException("weapon level " + ctl.WeaponLevel + ", wanted " + wantLevel);
        if (ShipSkins.Equipped(id) != wantSkin) throw new InvalidOperationException("equipped colourway " + ShipSkins.Equipped(id) + ", wanted " + wantSkin);
        shipX = ship.transform.position.x;
        homeY = ship.transform.position.y;
        sweep = true;
        camFollow = true;
        hideRoots = new GameObject[HideNames.Length];
        var secret = ctl.Secret;
        int level = ctl.WeaponLevel;
        Debug.Log("[SHIPPREVIEW] ship " + id + " flying " + ship.name + " weaponLevel " + level + " skin " + ShipSkins.Equipped(id) + " secret " + (secret != null ? secret.Power.ToString() : "none") + " pos " + ship.transform.position);
        if (power && secret == null) throw new InvalidOperationException("no secret power controller");

        bool withhold = Environment.GetEnvironmentVariable("SHIPPREVIEW_SMOKE_WITHHOLD") == "1";   // smoke test: the trigger never comes
        var scen = power ? PowerScene(id) : UltScene(id);
        if (scen.warm != null) yield return scen.warm();   // (unrecorded: an elite flying in, its first volley)
        ctl.Arm(power || withhold ? 9999f : LeadIn);
        if (secret != null) secret.SetMeter(0f);
        int ult0 = ctl.UltimatesFired, sec0 = secret != null ? secret.FireCount : 0;

        string tmp = master.Replace(".master.mp4", ".master.tmp.mp4");
        StartFfmpeg(tmp);
        Time.captureFramerate = CaptureRate;
        int total = Mathf.RoundToInt(len * CaptureRate);
        float clock = 0f;
        bool meterSet = false;
        for (int f = 0; f < total; f++)
        {
            if (scen.tick != null) scen.tick(clock);
            if (power && !meterSet && clock >= scen.t0 && !withhold) { meterSet = true; if (secret != null) secret.SetMeter(100f); if (scen.onFire != null) scen.onFire(); }
            else if (!power && secret != null) secret.SetMeter(0f);
            DriveDummies(1f / CaptureRate);
            if (f == 20 && Environment.GetEnvironmentVariable("SHIPPREVIEW_DUMP") == "1") DumpRenderers("clip");
            if (f % 60 == 0) Debug.Log("[SHIPPREVIEW] frame " + f + "/" + total + " dummies " + dummies.Count);
            // (batch mode never reaches WaitForEndOfFrame: the next frame's start reads what the last render left in the target)
            yield return null;
            if (f % Every == 0) WriteFrame();
            clock += 1f / CaptureRate;
        }
        Time.captureFramerate = 0;
        int ultFired = ctl.UltimatesFired - ult0, secFired = (secret != null ? secret.FireCount : 0) - sec0;
        bool encoded = CloseFfmpeg(ExpectedFrames(len));
        foreach (var d in dummies) if (d.go != null) Destroy(d.go);
        dummies.Clear();
        string line = "{\"clip\":\"" + name + "\",\"ship\":" + id + ",\"kind\":\"" + kind + "\",\"weaponLevel\":" + level +
                      ",\"ultimatesFired\":" + ultFired + ",\"secretFired\":" + secFired +
                      ",\"hull\":\"" + ship.name + "\",\"seconds\":" + len.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "}";
        manifest.AppendLine(line);
        Debug.Log("[SHIPPREVIEW] done " + line);
        if (!encoded) { File.Delete(tmp); throw new InvalidOperationException("ffmpeg output invalid"); }
        // a video that never shows the ability is not a clip
        if (power ? secFired <= 0 : ultFired <= 0) { File.Delete(tmp); throw new InvalidOperationException((power ? "the secret power" : "the ultimate") + " never fired"); }
        if (File.Exists(master)) File.Delete(master);
        File.Move(tmp, master);   // published only now, whole
        clipOk = true;
        yield return null;
    }

    static readonly string[] HideNames = { "Pool_planet_near", "Pool_planet_deep", "SpaceSun" };
    static GameObject FindHide(int i) { return GameObject.Find(HideNames[i]); }

    void DumpRenderers(string tag)
    {
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            string chain = r.name; var tr = r.transform.parent; int n = 0; while (tr != null && n++ < 3) { chain = tr.name + "/" + chain; tr = tr.parent; }
            if (chain.Contains("Pool_stars") || chain.Contains("Pool_dust") || chain.Contains("WeatherLayer") || chain.StartsWith("ship")) continue;
            Debug.Log("[SHIPPREVIEW-R] " + tag + " " + chain + " ord=" + r.sortingOrder + " c=" + r.bounds.center + " s=" + r.bounds.size);
        }
    }

    Vector2 Finger()
    {
        var cam = Camera.main;
        if (cam == null) return new Vector2(Screen.width * .5f, Screen.height * .2f);
        var sp = cam.WorldToScreenPoint(new Vector3(fingerX, homeY - ShipReach.FingerOffset, 0f));
        return new Vector2(sp.x, sp.y);
    }

    // ---- per frame upkeep ----------------------------------------------------------------------------------------
    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam != null && rt != null && cam.targetTexture != rt) cam.targetTexture = rt;
        if (cam != null && zoomBase > 0f)
        {
            cam.orthographicSize = zoomBase / zoom;
            // the ship sits in the lower third, targets above it inside the frame
            if (camFollow) { var cp = cam.transform.position; cam.transform.position = new Vector3(cp.x, homeY + cam.orthographicSize * .34f, cp.z); }
        }
        // a calm, identical backdrop: no planets, station/dock bodies or sun (the nebula, wisps, stars and dust stay)
        if (hideRoots != null)
            for (int i = 0; i < hideRoots.Length; i++) { if (hideRoots[i] == null) hideRoots[i] = FindHide(i); if (hideRoots[i] != null && hideRoots[i].activeSelf) hideRoots[i].SetActive(false); }
        if (!upkeep) return;
        if (lockHearts) collisionDetection.lifeCounter = 0;
        else if (collisionDetection.MAXLIFE > 1 && collisionDetection.lifeCounter >= collisionDetection.MAXLIFE - 1) collisionDetection.lifeCounter = collisionDetection.MAXLIFE - 2;
        if (RunLevel.XpQuarters > 0 || RunLevel.Level > 1) RunLevel.BeginRun();
        if (DronePicks.PendingCount > 0 && !DronePicks.IsOpen) DronePicks.BeginRun();
        if (!sweep) return;
        // nothing but the clip's own cast: whatever the world spawns by itself goes
        var live = ClearTarget.Live;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var t = live[i];
            if (t == null || t.Scenery || mine.Contains(t.gameObject)) continue;
            if (RunScore.IsHostileShot(t.gameObject)) continue;
            Destroy(t.gameObject);
        }
    }

    // ---- targets -------------------------------------------------------------------------------------------------
    int defIx;
    EnemyDef NextDef()
    {
        switch (defIx++ % 5)
        {
            case 1: return EnemyRoster.Fighter(0, 1);
            case 3: return EnemyRoster.Fighter(0, 2);
            default: return EnemyRoster.Pick(0, EnemyRole.Rock);
        }
    }

    Dummy Spawn(EnemyDef def, Vector2 p, Vector2 vel, bool natural = false)
    {
        if (def == null) return null;
        GameObject go = null;
        try { go = EnemyFactory.Create(def, new Vector3(p.x, p.y, 0f), Quaternion.identity, 1f, false, false); }
        catch (Exception e) { Debug.LogWarning("[SHIPPREVIEW] target: " + e.Message); }
        if (go == null) return null;
        if (!natural)
            foreach (var b in go.GetComponents<MonoBehaviour>())
                if (b is moveEnimes || b is moveItemEnmInStrightLine || b is EnemyBrain || b is ChaserEnemy) b.enabled = false;
        var d = new Dummy { go = go, ct = ClearTarget.Ensure(go), vel = natural ? Vector2.zero : vel };
        mine.Add(go);
        dummies.Add(d);
        return d;
    }

    // a block of targets above the ship: rows of cols, drifting slowly down
    void Block(int rows, int cols, float y0, float gapY = 1.0f, float spread = 1.15f, float drift = .35f)
    {
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                float x = shipX + (c - (cols - 1) * .5f) * spread + (r % 2 == 0 ? 0f : spread * .5f) * 0f;
                { var d = Spawn(NextDef(), new Vector2(x + UnityEngine.Random.Range(-.1f, .1f), y0 + r * gapY + UnityEngine.Random.Range(-.1f, .1f)), new Vector2(0f, -drift)); if (d != null) d.early = true; }
            }
    }

    void DriveDummies(float dt)
    {
        for (int i = dummies.Count - 1; i >= 0; i--)
        {
            var d = dummies[i];
            if (d.go == null || !d.go.activeInHierarchy) { dummyKills++; dummies.RemoveAt(i); continue; }
            if (d.vel != Vector2.zero) d.go.transform.position += (Vector3)(d.vel * dt);
            // drifting targets leave before they reach the hull (no hit flash in a clip); incoming hazards are meant to arrive
            if (d.go.transform.position.y < (d.early ? homeY + .9f : homeY - 2.5f)) { Destroy(d.go); dummies.RemoveAt(i); }
        }
    }

    // ---- scenes --------------------------------------------------------------------------------------------------
    class Scene
    {
        public Func<IEnumerator> warm;
        public Action<float> tick;
        public float t0 = 1.0f;       // power clips: when the meter is filled
        public Action onFire;
    }

    Scene UltScene(int id)
    {
        var s = new Scene();
        float y0 = homeY + 1.9f;
        float nextRow = 0f;
        // a block already on the board, and a fresh row now and then so the clip never runs out of things to hit
        Block(2, 4, y0, 1.1f, 1.05f, .3f);
        if (id == 14)
        {
            // Dove: the gust turns hostile shots back, so an elite is on the board firing at the ship
            s.warm = () => EliteWarm();
        }
        s.tick = clock =>
        {
            if (clock >= nextRow + 1.5f && clock < UltSeconds - 1.5f)
            {
                nextRow = clock;
                float xs = shipX;
                for (int c = 0; c < 4; c++) { var d = Spawn(NextDef(), new Vector2(xs + (c - 1.5f) * 1.05f, homeY + 4.2f), new Vector2(0f, -.3f)); if (d != null) d.early = true; }
            }
        };
        return s;
    }

    IEnumerator EliteWarm()
    {
        int before = ClearTarget.Live.Count;
        var dir = EliteDirector.Instance;
        if (dir != null) dir.SpawnGroup(0, 1);
        foreach (var t in ClearTarget.Live) mine.Add(t.gameObject);   // the elite (and what it carries) stays
        float limit = 14f, c = 0f;
        Time.captureFramerate = CaptureRate;
        while (c < limit && HostileShots.ActiveCount < 2)
        {
            foreach (var t in ClearTarget.Live) if (t != null && !t.Scenery && t.GetComponent<EliteShip>() != null) mine.Add(t.gameObject);
            c += 1f / CaptureRate;
            yield return null;
        }
        Debug.Log("[SHIPPREVIEW] elite warm " + c.ToString("0.0") + " s, hostile shots " + HostileShots.ActiveCount + " (live before " + before + ")");
        Time.captureFramerate = 0;
    }

    Scene PowerScene(int id)
    {
        var s = new Scene();
        float sy = homeY, sx = shipX;
        s.t0 = 0.7f;
        switch (ShipLoadoutTable.For(id).power)
        {
            case SecretPower.ShieldPulse:
            case SecretPower.BlinkDash:
                s.t0 = 0.4f;
                s.onFire = () =>
                {
                    Spawn(EnemyRoster.Pick(0, EnemyRole.Rock), new Vector2(sx, sy + 3.1f), new Vector2(0f, -4.2f));
                    Spawn(EnemyRoster.Fighter(0, 1), new Vector2(sx - 1.0f, sy + 3.6f), new Vector2(0f, -4.0f));
                };
                break;
            case SecretPower.PhaseCloak:
                s.t0 = 0.4f;
                s.onFire = () => { Spawn(EnemyRoster.Pick(0, EnemyRole.Rock), new Vector2(sx, sy + 3.1f), new Vector2(0f, -3.2f)); };
                break;
            case SecretPower.EmpStun:
                s.t0 = 0.5f;
                s.onFire = () =>
                {
                    for (int i = 0; i < 5; i++) Spawn(EnemyRoster.Fighter(0, 1 + (i & 1)), new Vector2(sx + (i - 2) * .68f, sy + 3.1f + (i % 2) * .7f), Vector2.zero, true);
                };
                break;
            case SecretPower.SolarNova:
                Close(sx, sy, new[] { new Vector2(-1.2f, 1.0f), new Vector2(1.2f, 1.3f), new Vector2(-.3f, 1.9f), new Vector2(.9f, .5f) });
                Far(sx, sy);
                break;
            case SecretPower.Thunderclap:
                Close(sx, sy, new[] { new Vector2(-1.1f, 1.1f), new Vector2(1.0f, 1.5f) });
                Far(sx, sy);
                break;
            case SecretPower.FlareDecoy:
                Close(sx, sy, new[] { new Vector2(-1.1f, 1.3f), new Vector2(1.2f, 1.0f) }, true);
                break;
            case SecretPower.TimeBubble:
                Close(sx, sy, new[] { new Vector2(-1.3f, 1.2f), new Vector2(1.2f, 1.6f), new Vector2(0f, 2.1f) });
                break;
            case SecretPower.TractorPull:
                Close(sx, sy, new[] { new Vector2(-1.3f, 1.8f), new Vector2(1.3f, 2.1f), new Vector2(0f, 2.5f) });
                break;
            case SecretPower.BlackHole:
                Close(sx, sy, new[] { new Vector2(-1.0f, 2.4f), new Vector2(1.0f, 2.6f), new Vector2(0f, 2.9f), new Vector2(-.5f, 1.9f) }, true);
                break;
            case SecretPower.CapacitorDump:
                Block(2, 4, sy + 1.6f, 1.1f, .95f, 0f);
                break;
            case SecretPower.IonBattery:
                score.pauseCounter = 3;
                s.onFire = () => { score.pauseCounter = 1; };
                Block(2, 3, sy + 1.8f, 1.1f, 1.0f, 0f);
                break;
            case SecretPower.GoldMagnet:
                s.t0 = 0.4f;
                {
                    // star dust in sight at the top of the frame (the trigger is 4+ pickups on screen; it falls on its own, so
                    // the meter is filled early); the magnet then pulls it in
                    var dust = Resources.Load<GameObject>("prefabs/smStar_1");
                    if (dust == null) throw new InvalidOperationException("no star dust prefab");
                    Vector2[] at = { new Vector2(-1.0f, 2.5f), new Vector2(1.0f, 2.7f), new Vector2(-.5f, 2.8f), new Vector2(.6f, 2.4f), new Vector2(0f, 2.6f), new Vector2(-1.2f, 2.2f) };
                    foreach (var a in at) { var go = Instantiate(dust, new Vector3(sx + a.x, sy + a.y, 0f), Quaternion.identity); PickupArt.ApplyInGameScale(go, dust); mine.Add(go); }
                }
                break;
            case SecretPower.Mending:
                lockHearts = false;
                s.onFire = () => { collisionDetection.lifeCounter = 1; };
                break;
            case SecretPower.HardShell:
                s.t0 = 0.6f;
                s.onFire = () => { Spawn(EnemyRoster.Pick(0, EnemyRole.Rock), new Vector2(sx, sy + 2.9f), new Vector2(0f, -1.1f)); };
                break;
            case SecretPower.AegisShield:
                s.t0 = 0.8f;
                s.tick = clock => { if (clock > 2.0f && !aegisRock) { aegisRock = true; Spawn(EnemyRoster.Pick(0, EnemyRole.Rock), new Vector2(sx, sy + 3.0f), new Vector2(0f, -3.2f)); } };
                aegisRock = false;
                break;
        }
        return s;
    }
    bool aegisRock;

    // hazards within the ship's reach, parked
    void Close(float sx, float sy, Vector2[] offs, bool fightersOnly = false)
    {
        int i = 0;
        foreach (var o in offs) Spawn(fightersOnly ? EnemyRoster.Fighter(0, 1 + (i++ & 1)) : NextDef(), new Vector2(sx + o.x, sy + o.y), Vector2.zero);
    }
    void Far(float sx, float sy)
    {
        Spawn(EnemyRoster.Pick(0, EnemyRole.Rock), new Vector2(sx - 1.1f, sy + 2.7f), Vector2.zero);
        Spawn(EnemyRoster.Fighter(0, 1), new Vector2(sx + 1.0f, sy + 2.8f), Vector2.zero);
    }

    // ---- frames out ----------------------------------------------------------------------------------------------
    StringBuilder ffErr;
    int framesWritten;

    void StartFfmpeg(string path)
    {
        if (File.Exists(path)) File.Delete(path);
        var psi = new ProcessStartInfo(ffmpegPath,
            "-y -loglevel error -f rawvideo -pix_fmt rgb24 -s " + W + "x" + H + " -r " + (CaptureRate / Every) +
            " -i - -vf vflip -c:v libx264 -pix_fmt yuv420p -crf 12 -preset fast -movflags +faststart \"" + path + "\"")
        { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true, CreateNoWindow = true };
        ffErr = new StringBuilder();
        framesWritten = 0;
        ff = Process.Start(psi);
        ff.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (ffErr) ffErr.AppendLine(e.Data); };
        ff.BeginErrorReadLine();
        ffIn = ff.StandardInput.BaseStream;
    }

    void WriteFrame()
    {
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        readTex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        RenderTexture.active = old;
        readTex.GetRawTextureData<byte>().CopyTo(frameBuf);
        ffIn.Write(frameBuf, 0, frameBuf.Length);
        framesWritten++;
    }

    // Closes the encoder; true only when it exited 0 and the file holds exactly the expected frames.
    bool CloseFfmpeg(int expectedFrames)
    {
        if (ff == null) return false;
        bool ok = false;
        try
        {
            ffIn.Close();
            if (!ff.WaitForExit(120000)) { ff.Kill(); Debug.LogError("[SHIPPREVIEW] ffmpeg timed out"); }
            else
            {
                ff.WaitForExit();
                ok = ff.ExitCode == 0 && framesWritten == expectedFrames;
                if (!ok) Debug.LogError("[SHIPPREVIEW] ffmpeg exit " + ff.ExitCode + ", frames written " + framesWritten + "/" + expectedFrames + ": " + ffErr);
            }
        }
        catch (Exception e) { Debug.LogError("[SHIPPREVIEW] ffmpeg: " + e.Message); }
        ff = null; ffIn = null;
        return ok;
    }

    void AbortFfmpeg()
    {
        if (ff == null) return;
        try { ff.Kill(); } catch (Exception) { }
        ff = null; ffIn = null;
    }

    // A finished master: readable and exactly the frames a clip of that length has.
    bool ValidMaster(string path, float seconds)
    {
        if (!File.Exists(path) || new FileInfo(path).Length < 1000) return false;
        string probe = Path.Combine(Path.GetDirectoryName(ffmpegPath) ?? "", "ffprobe");
        if (!File.Exists(probe)) probe = "ffprobe";
        try
        {
            var psi = new ProcessStartInfo(probe, "-v error -count_frames -select_streams v:0 -show_entries stream=nb_read_frames -of csv=p=0 \"" + path + "\"")
            { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd().Trim();
                p.WaitForExit();
                int n;
                return p.ExitCode == 0 && int.TryParse(o, out n) && n == ExpectedFrames(seconds);
            }
        }
        catch (Exception) { return false; }
    }
}
#endif
