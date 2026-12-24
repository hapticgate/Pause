using System.Collections;
using UnityEngine;

// The pause-teleport: lift your finger, touch somewhere else, and the ship
// blinks across the screen.
//
// It gives the blink a departure and arrival flash, and lets the ship clear whatever it materialises on top of -- so
// teleporting into a cluster is a real offensive option rather than a way to die instantly.
public class TeleportFx : MonoBehaviour
{
    [Tooltip("Anything tagged Enimey or Astr this close to the landing point is " +
             "destroyed on arrival.")]
    public static float BlastRadius = 0.95f;

    [Tooltip("Ignore tiny nudges -- only a real jump counts as a teleport.")]
    public static float MinimumJump = 0.85f;

    static TeleportFx runner;
    static AudioClip warpSound;

    // A blink that was paid for: the pause attack.
    public static void Play(Vector3 from, Vector3 to) { Play(from, to, BlinkKind.Paid); }

    // Blinks that struck / only repositioned (tests, diagnostics).
    public static int Strikes, Repositions;
    // The arrival flare of a blink that does no damage: the refused blink's dull grey, so it never reads as an attack.
    static readonly Color HarmlessArrival = new Color(0.75f, 0.78f, 0.85f, 0.5f);

    public static void Play(Vector3 from, Vector3 to, BlinkKind kind)
    {
        bool jump = Vector3.Distance(from, to) >= MinimumJump;
        if (!PauseBlink.Damages(kind))
        {
            // NOT PAID FOR (PauseBlink): the ship is moved and nothing is hurt -- not a boss, an elite or an ordinary enemy.
            // A press the game made free keeps the safe quarter second; the no-pause blink has none.
            Repositions++;
            if (!jump) return;
            if (PauseBlink.Safe(kind)) PlayerInvuln.BeginPauseSafe();
            Ensure();
            PlaySound();
            runner.StartCoroutine(Flash(Rig(), from, 0.9f, 1.6f, new Color(0.55f, 0.85f, 1f, 0.85f)));
            runner.StartCoroutine(Flash(Rig(), to, 1.5f, 0.5f, HarmlessArrival));
            return;
        }
        Strikes++;
        // a nudge is not a jump -- but a pause jump aimed at an elite always
        // connects, however short (EliteShip.TeleportStrike: one heart, PAUSE BLOCKED)
        if (!jump) { if (StrikeElites(to) > 0) PlayerInvuln.BeginPauseSafe(); return; }
        PlayerInvuln.BeginPauseSafe();   // the safe window after a pause jump (PauseAttackTuning; no-op with enemy_hp_bars off)

        Ensure();
        PlaySound();
        runner.StartCoroutine(Flash(Rig(), from, 0.9f, 1.6f, new Color(0.55f, 0.85f, 1f, 0.85f)));
        runner.StartCoroutine(Flash(Rig(), to, 1.7f, 0.5f, new Color(1f, 0.95f, 0.7f, 0.95f)));
        int kills = Strike(to);
        kills += PauseLine.Cut(from, to, LastStrikeHitBoss);   // the PAUSE LINE: every ordinary enemy between the lift and the landing
        BlinkWords.Show(kills, to);   // DOUBLE / TRIPLE ...: two or more at once
    }

    // Everything a first blink would otherwise build or load on its own frame (the cold open calls it while the pilot
    // is still learning to HOLD, so its blink across the curtain is a warm one): the runner (kept across scene loads,
    // so the first real run's first blink is warm too), its voice, the warp clip (loaded off the main thread: it is
    // imported to preload in the background) and two flash rigs. One piece per call; true once all are ready.
    public static bool Prewarm()
    {
        if (runner == null) { Ensure(); return false; }
        if (runner.GetComponent<AudioSource>() == null) { Voice(); return false; }
        bool playing = Application.isPlaying;   // (edit mode has no player loop to finish an async load on)
        if (warpSound == null && !warpMissing)
        {
            if (!playing) warpSound = Resources.Load<AudioClip>(WarpPath);
            else
            {
                if (warpLoad == null) { warpLoad = Resources.LoadAsync<AudioClip>(WarpPath); return false; }
                if (!warpLoad.isDone) return false;
                warpSound = warpLoad.asset as AudioClip;
                warpLoad = null;
            }
            warpMissing = warpSound == null;   // (no clip in this build: the blink is silent, as before)
            return false;
        }
        if (warpSound != null && playing)
        {
            if (warpSound.loadState == AudioDataLoadState.Unloaded) { warpSound.LoadAudioData(); return false; }
            if (warpSound.loadState == AudioDataLoadState.Loading) return false;
        }
        if (pool.Count < 2) { pool.Add(NewRig()); return false; }
        if (!PauseLine.Prewarm()) return false;   // the pause line's slash
        return true;
    }

    // Prewarmed (tests): a blink now builds and loads nothing.
    public static bool Warm
    {
        get { return runner != null && runner.GetComponent<AudioSource>() != null && (warpSound != null || warpMissing) && pool.Count >= 2; }
    }

    // Feedback for a teleport refused on cooldown -- a dull, collapsing ring
    // rather than the bright flare of a successful jump, so the two never read
    // as the same thing.
    public static void Denied(Vector3 at)
    {
        Ensure();
        runner.StartCoroutine(Flash(Rig(), at, 1.1f, 0.6f, new Color(0.75f, 0.78f, 0.85f, 0.45f)));
    }

    static void Ensure()
    {
        if (runner != null) return;
        runner = new GameObject("~TeleportFx").AddComponent<TeleportFx>();
        // (one runner for the session: a scene load keeps its voice and rigs)
        if (Application.isPlaying) DontDestroyOnLoad(runner.gameObject);
        pool.Clear();
    }

    static AudioSource Voice()
    {
        var source = runner.GetComponent<AudioSource>();
        if (source == null) { source = runner.gameObject.AddComponent<AudioSource>(); source.playOnAwake = false; }
        source.spatialBlend = 0f;
        return source;
    }

    // A compact 80s-style rising warp followed by a bright arrival chime.
    // The clip lives in Resources so this effect remains self-contained like
    // the portal visuals and needs no AudioSource wired in a scene.
    static void PlaySound()
    {
        if (warpSound == null) warpSound = Resources.Load<AudioClip>(WarpPath);
        if (warpSound == null || runner == null) return;
        Voice().PlayOneShot(warpSound, 0.78f);
    }

    const string WarpPath = "Audio/teleport_warp";
    static ResourceRequest warpLoad;
    static bool warpMissing;

    // Teleport kills (tests, diagnostics).
    public static int Kills;

    // Fixed buffer for the landing-zone query: nothing allocates per blink.
    static readonly Collider2D[] landedOn = new Collider2D[32];
    static ContactFilter2D everything = NoFilter();

    static ContactFilter2D NoFilter()
    {
        var f = new ContactFilter2D();
        f.NoFilter();
        return f;
    }

    // Erases every hazard the ship materialised on top of. Each is a real kill, paid like any other
    // (collisionDetection.AwardDestroyedTarget: kill points + ScoreRules.TeleportKillBonus with multipliers, popup,
    // secret meter, atlas log, achievements, dust), but blown apart with the teleport's own blast (TeleportKillFx).
    //
    // An ELITE is not erased: the blink costs it exactly one heart ("PAUSE BLOCKED"), then it ignores blinks for
    // EliteShip.BlinkGuardSeconds (EliteShip.TeleportStrike); only its last heart makes the blink a kill (paid as an
    // elite, ScoreRules.EliteDown, no blink bonus).
    //
    // The boss body hitbox (an IShipAttackTarget) is left alone: a blink never costs it a hit point. Its shots and
    // lane beams are plain hazards and are erased (boss shots pay ScoreRules.BossShot, beams nothing, like a shielded ram).
    public static int Strike(Vector3 at)
    {
        Physics2D.SyncTransforms();
        int n = Physics2D.OverlapCircle(at, BlastRadius, everything, landedOn);
        int kills = 0;
        bool bossHit = false;
        LastStrikeHitBoss = false;
        for (int i = 0; i < n; i++)
        {
            var col = landedOn[i];
            if (col == null) continue;
            var go = col.gameObject;
            if (!ClearTarget.IsHazard(go)) continue;
            if (EliteShip.TeleportStrike(go, at)) continue;   // an elite loses a heart; its shot is erased
            if (go.GetComponent<IShipAttackTarget>() != null)   // the boss body
            {
                // the pause rules (enemy_hp_bars): the blink costs the boss PauseAttackTuning.BossShare of its max HP, once per jump
                // (the Hollow Warden's body is not under the actor: it is a BossTarget flagged IsTwin on the same health pool)
                BossTarget twin;
                bool body = go.GetComponentInParent<BossActor>() != null || (go.TryGetComponent(out twin) && twin.IsTwin);
                if (!bossHit && PauseAttackTuning.Active && body)
                {
                    var encounter = BossEncounter.Instance;
                    if (encounter != null && encounter.PauseHit(at)) bossHit = LastStrikeHitBoss = true;
                }
                continue;
            }
            if (ShipAttackHits.AlreadyHit(go) || SeenBefore(go, i)) continue;
            Erase(go);
            kills++;
        }
        System.Array.Clear(landedOn, 0, n);
        return kills;
    }

    // Only the elites in the landing zone (a jump too short to flash).
    public static int StrikeElites(Vector3 at)
    {
        Physics2D.SyncTransforms();
        int n = Physics2D.OverlapCircle(at, BlastRadius, everything, landedOn);
        int hits = 0;
        for (int i = 0; i < n; i++)
        {
            var col = landedOn[i];
            if (col == null || SeenBefore(col.gameObject, i)) continue;
            var elite = col.GetComponent<EliteShip>();
            if (elite == null || !elite.Hittable) continue;
            if (EliteShip.TeleportStrike(col.gameObject, at)) hits++;
        }
        System.Array.Clear(landedOn, 0, n);
        return hits;
    }

    // One hazard with two colliders is still one kill (Destroy is deferred).
    static bool SeenBefore(GameObject go, int index)
    {
        for (int j = 0; j < index; j++)
            if (landedOn[j] != null && landedOn[j].gameObject == go) return true;
        return false;
    }

    // The last Strike took the boss's share (PauseLine: the line then leaves the boss alone -- once per jump).
    public static bool LastStrikeHitBoss { get; private set; }

    // A PAUSE LINE's cut (PauseLine): the same blast and the same payment as a landing's kill, without the blink's own +5
    // (only what the ship lands on is "blinked onto").
    public static void EraseCut(GameObject go)
    {
        Kills++;
        RailBombAnimator.Burst(go);
        TeleportKillFx.Spawn(go);
        collisionDetection.PlayExplosion();
        collisionDetection.AwardDestroyedTarget(go, 0);
        ClearTarget.Release(go);
        Pooled.Remove(go);
    }

    static void Erase(GameObject go)
    {
        Kills++;
        RailBombAnimator.Burst(go);   // a rail mine flashes its burst frame first (no-op otherwise)
        TeleportKillFx.Spawn(go);
        collisionDetection.PlayExplosion();
        collisionDetection.AwardDestroyedTarget(go, ScoreRules.TeleportKillBonus);
        ClearTarget.Release(go);
        Pooled.Remove(go);   // (a pooled enemy goes back to its pool)
    }

    // A flash's three layers, reused: kept under the runner, switched off between flashes.
    sealed class FlashRig
    {
        public GameObject go;
        public SpriteRenderer outer, inner, sparks;
    }

    static readonly System.Collections.Generic.List<FlashRig> pool = new System.Collections.Generic.List<FlashRig>(4);

    static FlashRig NewRig()
    {
        var r = new FlashRig { go = new GameObject("~TeleportVortex") };
        r.go.transform.SetParent(runner.transform, false);
        r.outer = MakeLayer(r.go.transform, "Vortex", Color.white, 60, 0);
        r.inner = MakeLayer(r.go.transform, "Core", Color.white, 61, 5);
        r.sparks = MakeLayer(r.go.transform, "Sparks", Color.white, 62, 10);
        r.go.SetActive(false);
        return r;
    }

    static FlashRig Rig()
    {
        for (int i = pool.Count - 1; i >= 0; i--)
        {
            var r = pool[i];
            pool.RemoveAt(i);
            if (r != null && r.go != null) return r;
        }
        return NewRig();
    }

    // The longest step a flash takes in one frame: a hitch never eats its animation (it plays out, a little late).
    public const float MaxFlashStep = 1f / 30f;
    public const float FlashSeconds = 0.32f;

    // Unscaled time: a teleport begins while the world is still frozen.
    static IEnumerator Flash(FlashRig rig, Vector3 at, float startScale, float endScale, Color tint)
    {
        var go = rig.go;
        go.transform.position = at;
        go.transform.localScale = Vector3.one * startScale;
        rig.outer.color = tint;
        rig.inner.color = new Color(0.65f, 0.92f, 1f, tint.a * 0.72f);
        rig.sparks.color = new Color(1f, 0.46f, 1f, tint.a * 0.38f);
        rig.inner.transform.localScale = Vector3.one * 0.72f;
        rig.sparks.transform.localScale = Vector3.one * 1.15f;
        go.SetActive(true);

        for (float t = 0f; t < FlashSeconds; t += Mathf.Min(Time.unscaledDeltaTime, MaxFlashStep))
        {
            if (go == null) yield break;
            float k = t / FlashSeconds;
            go.transform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, k);
            int frame = Mathf.FloorToInt(t * 35f);
            rig.outer.sprite = TeleportPortalSprites.FrameAt(frame);
            rig.inner.sprite = TeleportPortalSprites.FrameAt(frame + 5);
            rig.sparks.sprite = TeleportPortalSprites.FrameAt(frame + 10);
            rig.outer.transform.localRotation = Quaternion.Euler(0, 0, frame * 16f);
            rig.inner.transform.localRotation = Quaternion.Euler(0, 0, -frame * 10f);
            rig.sparks.transform.localRotation = Quaternion.Euler(0, 0, frame * 24f);
            Fade(rig.outer, tint.a * (1f - k));
            Fade(rig.inner, tint.a * 0.72f * (1f - k));
            Fade(rig.sparks, tint.a * 0.38f * (1f - k));
            yield return null;
        }
        if (go == null) yield break;
        go.SetActive(false);
        pool.Add(rig);
    }

    static SpriteRenderer MakeLayer(Transform parent, string name, Color tint, int order, int frame)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = TeleportPortalSprites.FrameAt(frame);
        sr.color = tint;
        sr.sortingOrder = order;
        return sr;
    }

    static void Fade(SpriteRenderer renderer, float alpha)
    {
        var color = renderer.color;
        color.a = alpha;
        renderer.color = color;
    }
}
