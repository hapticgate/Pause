using UnityEngine;

// THE PAUSE LINE. The ship does not teleport, it moves infinitely fast: a PAID blink (or a PERFECT one) cuts every
// ORDINARY enemy, rock and mine between the point the finger lifted and the point it landed. The frozen board becomes
// an aiming problem: where does the finger go so the line runs through four of them?
//
//   who      ordinary hazard bodies only. Hostile SHOTS are not cut (a line through a boss's wall would be a free pass).
//            An ELITE on the line takes its existing pause share, once (EliteShip.TeleportStrike: its own blink guard);
//            a BOSS takes its existing share once per jump, and not at all if the landing already took it.
//   paid     only from TeleportFx.Play's paid branch: a free press or a no-pause blink draws no line and cuts nothing.
//   how      one CircleCast along the path, to where the landing's own blast begins (TeleportFx.Strike owns that), at most
//            MaxCut victims, nearest first. They break one after another, Stagger apart (real time: the world has just
//            resumed), each a normal kill through the teleport's own blast -- paid like any kill, WITHOUT the blink's +5
//            bonus: only the enemy the ship lands on is "blinked onto".
//   look     one hair-thin pale slash from lift to landing, gone in SlashSeconds: thin, low glow, never over the hull
//            (it ends at the landing flare). One pooled sprite; nothing is created per blink.
//   count    the landing's kills and the line's are one number: BlinkWords says DOUBLE / TRIPLE / PAUSE x5.
//
// SCORE. A cut pays its kill points with the run's chain and the pause's own x2 window, exactly as if a drone had shot it
// in that window; MaxCut bounds one line (docs: fun_ideas estimate in the PR). Dust falls as for any kill.
public static class PauseLine
{
    public const float HalfWidth = .3f;        // the cut's reach either side of the path (world units)
    public const int MaxCut = 8;               // ordinary victims of one line
    public const float Stagger = .045f;        // s between two breaks along the line
    public const float SlashSeconds = .2f;
    public const float SlashWidth = .045f;     // world units: a hair
    public const float SlashAlpha = .7f;
    public const int SlashOrder = 59;          // under the blink's flares (60+)
    public const float StrayDistance = 1.6f;   // a queued victim that is no longer near where it was cut is another body (a pooled reuse): left alone
    static readonly Color SlashColour = new Color(1f, .96f, .82f, 1f);

    // (a list that grows: dust, pickups and shots on the path must not crowd the enemies out of a fixed buffer)
    static readonly System.Collections.Generic.List<RaycastHit2D> hits = new System.Collections.Generic.List<RaycastHit2D>(512);
    static ContactFilter2D filter = NoFilter();
    static ContactFilter2D NoFilter() { var f = new ContactFilter2D(); f.NoFilter(); return f; }

    // the breaks still to come
    static readonly GameObject[] queued = new GameObject[MaxCut];
    static readonly Vector2[] queuedAt = new Vector2[MaxCut];
    static readonly float[] due = new float[MaxCut];
    static int pending;
    static float clock;

    // the slash
    static PauseLineRunner runner;
    static SpriteRenderer slash;
    static Sprite slashSprite;
    static float slashAge = 99f;

    // tests, diagnostics
    public static int Lines { get; private set; }
    public static int Cuts { get; private set; }        // breaks carried out
    public static int LastQueued { get; private set; }  // ordinary victims of the last line
    public static bool LastHitBoss { get; private set; }
    public static int LastElites { get; private set; }
    public static int Pending { get { return pending; } }
    public static bool SlashShowing { get { return slash != null && slash.enabled; } }
    public static SpriteRenderer Slash { get { return slash; } }

    public static void Reset()
    {
        for (int i = 0; i < MaxCut; i++) queued[i] = null;
        pending = 0;
        clock = 0f;
        slashAge = 99f;
        if (slash != null) slash.enabled = false;
        Lines = Cuts = LastQueued = LastElites = 0;
        LastHitBoss = false;
    }

    // TeleportFx.Play, a paid jump, AFTER the landing's Strike. Returns the ordinary victims it queued.
    public static int Cut(Vector3 from, Vector3 to, bool landingHitBoss)
    {
        Lines++;
        LastQueued = 0; LastElites = 0; LastHitBoss = false;
        Flush();   // (a second line before the first has finished: its breaks happen now, never lost)
        Vector2 a = from, b = to;
        Vector2 d = b - a;
        float length = d.magnitude;
        float reach = length - TeleportFx.BlastRadius;   // the landing's blast is Strike's
        ShowSlash(a, b, length);
        if (reach <= .05f) return 0;
        d /= length;
        Physics2D.SyncTransforms();
        int n = Physics2D.CircleCast(a, HalfWidth, d, filter, hits, reach);
        // only what can be cut, then nearest first (the cast's order is not promised across engine versions)
        int kept = 0;
        for (int i = 0; i < n; i++)
            if (hits[i].collider != null && ClearTarget.IsHazard(hits[i].collider.gameObject)) hits[kept++] = hits[i];
        n = kept;
        for (int i = 1; i < n; i++)
        {
            var h = hits[i]; int j = i - 1;
            while (j >= 0 && hits[j].distance > h.distance) { hits[j + 1] = hits[j]; j--; }
            hits[j + 1] = h;
        }
        bool bossDone = landingHitBoss;
        int count = 0;
        for (int i = 0; i < n; i++)
        {
            var go = hits[i].collider.gameObject;
            Vector3 at = hits[i].point;
            EliteShip elite;
            if (go.TryGetComponent(out elite))
            {
                // its existing share, once: a second touch inside its blink guard costs nothing
                if (elite.Hittable) { EliteShip.TeleportStrike(go, at); LastElites++; }   // (arriving or leaving counts: EliteShip.Reach)
                continue;
            }
            if (go.GetComponent<IShipAttackTarget>() != null)
            {
                BossTarget twin;
                bool body = go.GetComponentInParent<BossActor>() != null || (go.TryGetComponent(out twin) && twin.IsTwin);
                if (!bossDone && body && PauseAttackTuning.Active)
                {
                    var encounter = BossEncounter.Instance;
                    if (encounter != null && encounter.PauseHit(at)) { bossDone = true; LastHitBoss = true; }
                }
                continue;
            }
            if (RamKill.NotAHazardBody(go)) continue;       // hostile shots, lasers, attack hazards: not cut
            if (ShipAttackHits.AlreadyHit(go) || Queued(go, count)) continue;
            if (count >= MaxCut) continue;
            queued[count] = go;
            queuedAt[count] = go.transform.position;
            due[count] = clock + Stagger * (count + 1);
            count++;
        }
        hits.Clear();
        pending = count;
        LastQueued = count;
        if (count > 0) EnsureRunner();
        return count;
    }

    static bool Queued(GameObject go, int count)
    {
        for (int i = 0; i < count; i++) if (queued[i] == go) return true;
        return false;
    }

    // Real seconds (the runner; tests call it): the breaks that are due, and the slash's fade.
    public static void Advance(float dt)
    {
        if (dt <= 0f) return;
        clock += dt;
        if (pending > 0)
        {
            int left = 0;
            for (int i = 0; i < MaxCut; i++)
            {
                if (queued[i] == null) continue;
                if (due[i] > clock) { left++; continue; }
                Break(i);
            }
            pending = left;
        }
        if (slash != null && slash.enabled)
        {
            slashAge += dt;
            if (slashAge >= SlashSeconds) slash.enabled = false;
            else
            {
                float k = 1f - slashAge / SlashSeconds;
                var c = SlashColour; c.a = SlashAlpha * k * k;
                slash.color = c;
            }
        }
    }

    static void Flush()
    {
        for (int i = 0; i < MaxCut; i++) if (queued[i] != null) Break(i);
        pending = 0;
    }

    static void Break(int i)
    {
        var go = queued[i];
        queued[i] = null;
        // gone, killed by something else meanwhile, or the same pooled body flying again somewhere else: nothing to do
        if (go == null || !go.activeInHierarchy || ShipAttackHits.AlreadyHit(go)) return;
        if (((Vector2)go.transform.position - queuedAt[i]).sqrMagnitude > StrayDistance * StrayDistance) return;
        Cuts++;
        TeleportFx.EraseCut(go);
    }

    // ---- the slash ----

    static void EnsureRunner()
    {
        if (runner != null || !Application.isPlaying) return;
        var go = new GameObject("~PauseLine");
        Object.DontDestroyOnLoad(go);
        runner = go.AddComponent<PauseLineRunner>();
    }

    // Built ahead of the first paid blink (TeleportFx.Prewarm): the sprite and its renderer.
    public static bool Prewarm()
    {
        if (slash != null) return true;
        EnsureRunner();
        if (slashSprite == null)
        {
            // 8 x 1, soft at both ends: one texture for every slash
            var tex = new Texture2D(8, 1, TextureFormat.RGBA32, false) { name = "~PauseLineTex", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[8];
            for (int i = 0; i < 8; i++) px[i] = new Color32(255, 255, 255, (byte)(i == 0 || i == 7 ? 0 : i == 1 || i == 6 ? 150 : 255));
            tex.SetPixels32(px);
            tex.Apply(false, true);
            slashSprite = Sprite.Create(tex, new Rect(0, 0, 8, 1), new Vector2(.5f, .5f), 8f, 0, SpriteMeshType.FullRect);
            slashSprite.hideFlags = HideFlags.HideAndDontSave;
        }
        var go = new GameObject("~PauseLineSlash", typeof(SpriteRenderer));
        if (runner != null) go.transform.SetParent(runner.transform, false);
        else go.hideFlags = HideFlags.HideAndDontSave;
        slash = go.GetComponent<SpriteRenderer>();
        slash.sprite = slashSprite;
        slash.sortingOrder = SlashOrder;
        slash.enabled = false;
        return false;
    }

    static void ShowSlash(Vector2 a, Vector2 b, float length)
    {
        if (slash == null) Prewarm();
        if (slash == null || length <= .05f) return;
        // from the lift to the edge of the landing flare: it never crosses the hull
        float shown = Mathf.Max(.05f, length - .45f);
        Vector2 dir = (b - a) / length;
        Vector2 mid = a + dir * (shown * .5f);
        var t = slash.transform;
        t.position = new Vector3(mid.x, mid.y, 0f);
        t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        t.localScale = new Vector3(shown, SlashWidth * 8f, 1f);   // (the sprite is 1 x 1/8 world units at scale 1)
        var c = SlashColour; c.a = SlashAlpha;
        slash.color = c;
        slash.enabled = true;
        slashAge = 0f;
        EnsureRunner();
    }
}

// The line's clock: real time (a blink begins while the world is still frozen, and the resume slow-mo must not stretch it).
public sealed class PauseLineRunner : MonoBehaviour
{
    void Update() { PauseLine.Advance(Mathf.Min(Time.unscaledDeltaTime, 1f / 30f)); }
}
