using UnityEngine;

// THE GRAVITY RUN (docs/altitude-change.md, "The gravity run"; 1.3.0): the low section of the altitude change, from the PULL
// (the dive's first frame, once the cloud cover is up) until the BOSS APPROACH -- the wind-down's "ASCENDING" on an ordinary
// world, the denied climb's "ASCENDING" on a low boss world (Desert, Tide). An adrenaline rush:
//
//   THE PULL     the dive itself: nothing hits the ship (AltitudeChange.DiveShield) and no elite takes or deals damage --
//                an elite on the board flees (EliteDogfight), immune (EliteShip.TakeHeartDamage), and starts no attack.
//   THE ELITES   down low, ALWAYS ENGAGEABLE (ElitesHeld): a dogfight elite holds the board inside the guns' reach -- no
//                break-off passes, no last-heart hide, no timed retreat, no roaming off the view -- and the guns hit it
//                GunEliteDamage x as hard, through its shield links and plates.
//   THE REWARDS  x3 star dust, x2 atoms of every kind, the drone guns firing x1.5 as fast, and the RUSH GUNS (RushGuns: new
//                temporary gun pickups, gone at the boss approach, never saved).
//   THE FEEL     a warm edge tint pulsing on the song's beat, the song driven a touch faster, the speed lines held brighter.
//
// Every number is GravityRunTuning's. Stepped by AltitudeChange with the backdrop's SCALED dt (a PAUSE holds all of it); a
// frame allocates nothing.
public static class GravityRun
{
    // ---- the window ----

    static AltitudePass Pass => AltitudeChange.Set != null ? AltitudeChange.Pass : null;

    // The pull: the dive is under way.
    public static bool Pulling
    {
        get { var p = Pass; return p != null && p.Phase == AltitudePhase.Dive; }
    }

    // The gravity run is on: the pull, then down low until the boss approach.
    public static bool Active
    {
        get
        {
            var p = Pass;
            if (p == null || !FeatureFlags.On(FeatureFlags.GravityRun)) return false;   // (developer FEATURE FLAGS)
            if (p.Phase == AltitudePhase.Dive) return true;
            return p.Phase == AltitudePhase.Low && p.ReachedLow && !p.WindDown && !p.Beat && !p.Locked && !p.PassOver;
        }
    }

    // Down low in the run (after the pull): the elites hold the board in reach.
    public static bool ElitesHeld => Active && !Pulling;

    // ---- the multipliers (1 outside the run) ----
    public static float DustRate => Active ? GravityRunTuning.DustMultiplier : 1f;
    public static float AtomRate => Active ? GravityRunTuning.AtomMultiplier : 1f;
    public static float FireRate => Active ? GravityRunTuning.FireRateMultiplier : 1f;
    public static float EliteGunDamage => ElitesHeld ? GravityRunTuning.GunEliteDamage : 1f;

    // What one atom of `kind` released now costs its planet's allowance: 1 outside the run; inside it every AtomMultiplier-th
    // one of a kind is charged, so the run hands out AtomMultiplier x the atoms without starving the rest of the planet.
    static readonly float[] owed = new float[8];
    public static int ChargeAtom(AtomKind kind)
    {
        if (!Active) return 1;
        int k = Mathf.Clamp((int)kind, 0, owed.Length - 1);
        owed[k] += 1f / GravityRunTuning.AtomMultiplier;
        if (owed[k] < 1f - 1e-4f) return 0;
        owed[k] -= 1f;
        return 1;
    }

    // ---- what happened (tests) ----
    public static int Runs { get; private set; }          // gravity runs begun (the pull)
    public static int Ends { get; private set; }          // ... and ended (the boss approach, or the pass let go)
    public static float Feel { get; private set; }        // the rush's feel: 0 .. 1
    public static float TintNow { get; private set; }     // the edge tint's alpha this frame
    public static float MusicPitchNow { get; private set; } = 1f;
    public static int Heartbeats { get; private set; }

    static bool wasActive;
    static float runClock, beatClock;
    static double lastBeat = double.NaN;
    static SpriteRenderer tint;
    static bool pitched;

    // One frame (AltitudeChange.Step), dt scaled.
    public static void Step(float dt)
    {
        bool active = Active;
        if (active && !wasActive) Begin();
        if (!active && wasActive) End();
        wasActive = active;
        if (active && dt > 0f) runClock += dt;
        RushGuns.Step(dt, active, ElitesHeld, runClock);
        StepFeel(dt);
    }

    static void Begin()
    {
        Runs++;
        runClock = 0f;
        for (int i = 0; i < owed.Length; i++) owed[i] = 0f;
    }

    static void End()
    {
        Ends++;
        RushGuns.EndRun();
        for (int i = 0; i < owed.Length; i++) owed[i] = 0f;
    }

    // ---- the feel ----

    static void StepFeel(float dt)
    {
        float target = ElitesHeld ? 1f : 0f;
        if (dt > 0f)
        {
            float rate = target > Feel ? 1f / GravityRunTuning.FeelIn : 1f / GravityRunTuning.FeelOut;
            Feel = Mathf.MoveTowards(Feel, target, rate * dt);
        }
        // the beat: the song's own clock where it has one, else a plain FallbackBeatSeconds beat on the world's clock
        float pulse = 0f;
        if (Feel > 0f)
        {
            double beat = double.NaN;
            if (Application.isPlaying)
            {
                LevelBeat.Tick();
                var src = LevelBeat.Source;
                if (src != null) beat = src.BeatNow;
            }
            if (double.IsNaN(beat)) { beatClock += Mathf.Max(0f, dt); beat = beatClock / AltitudeTuning.FallbackBeatSeconds; }
            float frac = (float)(beat - System.Math.Floor(beat));
            pulse = Mathf.Exp(-frac * 5f);
            if (!double.IsNaN(lastBeat) && System.Math.Floor(beat) > System.Math.Floor(lastBeat) && dt > 0f && Feel >= 1f &&
                ((long)System.Math.Floor(beat)) % GravityRunTuning.HeartbeatBeats == 0)
            {
                Heartbeats++;
                if (Application.isPlaying) Haptics.Play(Haptics.Pulse.Light);
            }
            lastBeat = beat;
        }
        else lastBeat = double.NaN;
        TintNow = Feel * (GravityRunTuning.TintAlpha + GravityRunTuning.TintPulse * pulse);
        DrawTint();
        // the song driven a touch faster (and let go exactly once the rush is over)
        MusicPitchNow = Mathf.Lerp(1f, GravityRunTuning.MusicPitch, Feel);
        if (Application.isPlaying && !KillCamMusic.Muffling)
        {
            var music = WorldMusic.BackgroundSource;
            if (music != null && (Feel > 0f || pitched))
            {
                music.pitch = MusicPitchNow;
                pitched = Feel > 0f;
            }
        }
    }

    static void DrawTint()
    {
        if (TintNow <= .002f) { if (tint != null) tint.enabled = false; return; }
        var cam = CameraFit.Main != null ? CameraFit.Main : Camera.main;
        if (cam == null || !cam.orthographic) return;
        if (tint == null)
        {
            var go = new GameObject("~GravityRunTint");
            tint = go.AddComponent<SpriteRenderer>();
            tint.sprite = HitFeedback.VignetteSprite;
            tint.sortingLayerName = "Default";
            tint.sortingOrder = HitFeedback.FlashOrder - 1;   // under the hit's red flash
        }
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        Vector3 c = cam.transform.position;
        tint.transform.position = new Vector3(c.x, c.y, 0f);
        tint.transform.localScale = new Vector3(2f * halfW, halfH, 1f);   // (the vignette sprite is 1 x 2 world units)
        Color col = GravityRunTuning.TintColor;
        col.a = Mathf.Clamp01(TintNow);
        tint.color = col;
        tint.enabled = true;
    }

    // The speed lines held down low (AltitudeVeil): brighter through the rush.
    public static float StreakLowAlpha => Mathf.Lerp(AltitudeTuning.StreakLowAlpha, GravityRunTuning.StreakAlpha, Feel);

    // Back to nothing (AltitudeChange.Reset: a new set, a way out of the run, tests).
    public static void Reset()
    {
        if (wasActive) Ends++;
        wasActive = false;
        runClock = beatClock = 0f;
        lastBeat = double.NaN;
        Feel = 0f; TintNow = 0f;
        for (int i = 0; i < owed.Length; i++) owed[i] = 0f;
        if (tint != null) BossUtil.Kill(tint.gameObject);
        tint = null;
        if (pitched && Application.isPlaying)
        {
            var music = WorldMusic.BackgroundSource;
            if (music != null) music.pitch = 1f;
        }
        pitched = false;
        MusicPitchNow = 1f;
        RushGuns.EndRun();
    }

    public static void ResetCounters() { Runs = Ends = Heartbeats = 0; RushGuns.ResetCounters(); }
}
