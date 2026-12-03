using System.Collections.Generic;
using UnityEngine;

// ShipAttackRunner's Abduct & Hurl (UFO) against a BOSS, continued from ShipAttacksV3.AbductGale.cs (user, 2026-12-02: "for ufo
// it makes more sense to grab a set of enemy projectile and sent it back in case of a boss").
//
// While a boss is up the beam is a tractor on HOSTILE SHOTS before anything else: GRAB, HOLD, THROW (the Dove's gust, by
// contrast, turns shots back the instant it touches them).
//   GRAB   up to AttackV3.GrabMax boss / elite shots in the beam's column (GrabHalfWidth either side of the nose, from
//          GrabReachBelow under it up to the beam's range), nearest first. Each is taken out of play at once (it can never
//          hurt the ship again) and drawn by this run as a captured shot: its own drawing, tractor-tinted, with a tractor rim
//          (GrabbedShot). The beam widens onto the cluster and a thin tractor core runs to each shot while it is reeled in
//          (GrabPullSeconds).
//   HOLD   the captured shots swirl on a ring over the ship (HoldAhead above the nose, GrabOrbit across) for GrabHoldSeconds,
//          riding with it. They are harmless, and they shield: any hostile shot that runs into the ring is shot down.
//   THROW  all of them leave together as one volley at the boss and home on it (GrabTurnRate). Each one that reaches it lands
//          an equal share of UfoVolleyBossWeight, through ShipAttackHits with this firing's boss cap (UfoBossHeartsPerFiring,
//          AttackRun.bossCap): a whole volley is about 2.25 hearts, a shot that misses (the boss gone, off screen) deals nothing.
// With no hostile shot in the column the firing falls back to lifting an ordinary enemy and hurling it at the boss, and
// with nothing to lift to the beam's direct hit on the boss (StartAbduct), so a firing never does nothing to a boss.
public partial class ShipAttackRunner
{
    public const float GrabHalfWidth = 1.8f, GrabReachBelow = .6f;
    public const float GrabPullSeconds = .2f, GrabHoldSeconds = .5f;
    public const float GrabOrbit = .55f, GrabSpin = 9f, GrabShieldRadius = .3f, GrabBeamWide = .9f;
    public const float GrabTurnRate = 720f;   // degrees a second the volley's shots turn toward the boss
    // A whole volley on the boss: the same as the old beam touch + hurl, (1 + 2) x .75 = 2.25 hearts, split over its shots.
    public const float UfoVolleyBossWeight = UfoBeamBossWeight + UfoHurlBossWeight;
    public const float UfoBossHeartsPerFiring = UfoVolleyBossWeight * ShipAttackHits.UltimateBossDamageScale;

    static readonly List<IHostileShot> grabPick = new List<IHostileShot>(AttackV3.GrabMax);

    // Counters (tests, previews): hostile shots the tractor took, and volley shots that reached the boss.
    public static int ShotsGrabbed, VolleyHits;

    // This runner's captured shots right now: on the hold ring (`thrown` false) or flying back (true).
    public int GrabbedShots(bool thrown, List<Vector2> at = null)
    {
        if (at != null) at.Clear();
        int c = 0;
        for (int i = 0; i < runs.Length; i++)
        {
            var r = runs[i];
            if (r == null || !r.active || r.v3 == null || !r.v3.grabbing) continue;
            bool past = r.v3.clock >= GrabPullSeconds + GrabHoldSeconds;
            if (past != thrown) continue;
            for (int g = 0; g < r.v3.gCount; g++)
                if (r.v3.gLive[g]) { c++; if (at != null) at.Add(r.v3.gPos[g]); }
        }
        return c;
    }

    // Where the captured shots swirl (the hold ring's centre, over the nose).
    public Vector2 HoldCentre => (Vector2)Nose + Vector2.up * HoldAhead;

    // Is a hostile shot at `p` (radius r) in the tractor's column above `nose`?
    public static bool InGrabColumn(Vector2 nose, Vector2 p, float r, float range)
    {
        float dy = p.y - nose.y;
        return dy >= -GrabReachBelow - r && dy <= range + r && Mathf.Abs(p.x - nose.x) <= GrabHalfWidth + r;
    }

    // Where captured shot k of n sits on the hold ring `seconds` into the firing (the ring spins; it rides with the ship).
    public static Vector2 GrabSlot(Vector2 nose, int k, int n, float seconds)
    {
        Vector2 centre = nose + Vector2.up * HoldAhead;
        float r = n <= 1 ? GrabOrbit * .45f : GrabOrbit;
        float a = k * Mathf.PI * 2f / Mathf.Max(1, n) + seconds * GrabSpin;
        return centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * .7f) * r;
    }

    // The tractor takes the shots (a boss is up). False: there are none in the column, the caller falls back.
    bool StartGrab(AttackRun run, AttackV3 v, Vector3 nose, ClearTarget boss)
    {
        var l = run.loadout;
        var shots = HostileShots.All;
        grabPick.Clear();
        for (int pick = 0; pick < AttackV3.GrabMax; pick++)
        {
            IHostileShot best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < shots.Count; i++)
            {
                var s = shots[i];
                if (s == null || (Object)s == null || !s.ShotCollidable || !s.ShotShovable || s.ShotMass == HostileShots.Fixed) continue;
                if (grabPick.Contains(s)) continue;
                Vector2 p = s.ShotPosition;
                if (!InGrabColumn(nose, p, s.ShotRadius, l.range)) continue;
                float sq = (p - (Vector2)nose).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = s; }
            }
            if (best == null) break;
            grabPick.Add(best);
        }
        if (grabPick.Count == 0) return false;

        run.bossCap = UfoBossHeartsPerFiring;
        v.grabbing = true;
        v.thrown = false;
        v.gBoss = boss;
        v.clock = 0f;
        v.gCount = grabPick.Count;
        Vector2 centre = Vector2.zero;
        for (int k = 0; k < grabPick.Count; k++)
        {
            var s = grabPick[k];
            Vector2 p = s.ShotPosition;
            centre += p;
            // its drawing, read before it goes back to its pool
            Sprite art = null;
            float size = s.ShotRadius * 2.4f, deg = 0f;
            if (s is Component sc)
            {
                var sr = sc.GetComponent<SpriteRenderer>();
                if (sr != null && sr.sprite != null)
                {
                    art = sr.sprite;
                    size = sc.transform.lossyScale.x;
                    deg = sc.transform.eulerAngles.z;
                }
            }
            s.ShotPop(p);   // out of play: it can never hurt the ship again
            ShotsGrabbed++;
            if (v.gFx[k] == null) v.gFx[k] = new GrabbedShot(TractorTint, 71);
            v.gFx[k].Show(art, size, deg, p);
            v.gFrom[k] = v.gPos[k] = p;
            v.gVel[k] = Vector2.zero;
            v.gLive[k] = true;
            if (v.link[k] == null || !v.link[k].Alive) v.link[k] = new AttackLink(TractorTint, 70, TractorCoreArt);
            v.link[k].Hide();
        }
        centre /= grabPick.Count;
        // the beam widens onto the cluster (the same beam art the lift uses)
        v.fx[0] = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, nose, new Vector3(GrabBeamWide, 1f, 1f), 0f,
            ShipFxArt.LoopTicks, true, 0f, null, Vector3.zero, 69).Owned(run);
        BeamTo(run, v.fx[0], nose, centre, GrabBeamWide);
        grabPick.Clear();
        return true;
    }

    void StepGrab(AttackRun run, AttackV3 v, float dt)
    {
        v.clock += dt;
        Vector3 nose = Nose;
        int n = v.gCount;
        if (v.clock < GrabPullSeconds + GrabHoldSeconds)
        {
            // GRAB, then HOLD: reeled in onto the spinning ring over the ship; anything hostile that runs into it is shot down
            float k = Mathf.Clamp01(v.clock / GrabPullSeconds);
            float e = k * k * (3f - 2f * k);
            Vector2 centre = Vector2.zero;
            for (int g = 0; g < n; g++)
            {
                if (!v.gLive[g]) continue;
                Vector2 prev = v.gPos[g];
                Vector2 now = Vector2.Lerp(v.gFrom[g], GrabSlot(nose, g, n, v.clock), e);
                v.gPos[g] = now;
                centre += now;
                HostileShots.ShootDownAlong(prev, now, GrabShieldRadius);
                if (v.gFx[g] != null) v.gFx[g].Move(now, v.clock * 360f + g * 60f, k);
                if (v.link[g] != null)
                {
                    if (k < 1f) v.link[g].Set(nose, now, Mathf.Lerp(.07f, .03f, e), Mathf.Lerp(.35f, .95f, e));
                    else v.link[g].Hide();
                }
            }
            centre /= Mathf.Max(1, n);
            // the beam follows the cluster in and narrows onto the ring, holding it
            BeamTo(run, v.fx[0], nose, centre, Mathf.Lerp(GrabBeamWide, TractorNarrow * 2f, e));
            return;
        }
        Vector2 mark = Vector2.zero;
        var boss = v.gBoss;
        if (boss == null || !boss.isActiveAndEnabled)
        {
            boss = null;
            ShipTargets.Collect(targets);
            for (int i = 0; i < targets.Count && boss == null; i++)
            {
                var t = targets[i];
                if (t != null && t.isActiveAndEnabled && ShipTargets.IsBossTarget(t)) boss = t;
            }
            v.gBoss = boss;
        }
        if (boss != null) mark = boss.transform.position;
        if (!v.thrown)
        {
            // THROW: the whole ring leaves at once, each shot straight at the boss
            v.thrown = true;
            v.at[0] = v.clock;
            for (int g = 0; g < n; g++)
            {
                if (!v.gLive[g]) continue;
                Vector2 d = boss != null ? mark - v.gPos[g] : Vector2.up;
                v.gVel[g] = (d.sqrMagnitude > 1e-6f ? d.normalized : Vector2.up) * ReturnSpeed;
                if (v.link[g] != null) v.link[g].Hide();
            }
            if (v.fx[0] != null && v.fx[0].Active && v.fx[0].Run == run) v.fx[0].Stop();
            v.fx[0] = null;
        }
        Rect view = ShipTargets.View(.5f);
        bool any = false;
        float share = UfoVolleyBossWeight / Mathf.Max(1, n);
        for (int g = 0; g < n; g++)
        {
            if (!v.gLive[g]) continue;
            Vector2 prev = v.gPos[g], vel = v.gVel[g];
            if (boss != null)
            {
                Vector2 want = mark - prev;
                if (want.sqrMagnitude > 1e-6f)
                {
                    float turn = Vector2.SignedAngle(vel, want);
                    float step = Mathf.Clamp(turn, -GrabTurnRate * dt, GrabTurnRate * dt);
                    vel = (Vector2)(Quaternion.Euler(0f, 0f, step) * vel);
                }
            }
            Vector2 now = prev + vel * dt;
            v.gVel[g] = vel;
            v.gPos[g] = now;
            HostileShots.ShootDownAlong(prev, now, ReturnRadius);
            if (v.gFx[g] != null) v.gFx[g].Move(now, ReturnAngle(vel), 1f);
            float along;
            bool hit = boss != null && SegmentHits(prev, now, mark, ReturnRadius + boss.Radius * .7f, out along);
            if (hit)
            {
                Burst(run, now, .9f);
                UltimateAudio.Hit(ship, "hurl_impact");
                VolleyHits++;
                ShipAttackHits.Hit(boss.gameObject, ship, share, ref run.budget, HitKind.Ultimate, run);
            }
            if (hit || v.clock - v.at[0] >= ReturnSeconds || (view.width < 100f && !view.Contains(now)))
            {
                v.gLive[g] = false;
                if (v.gFx[g] != null) v.gFx[g].Hide();
                continue;
            }
            any = true;
        }
        if (!any) { v.Release(); run.active = false; }
    }
}

// A hostile shot the UFO's tractor holds (or has thrown): the shot's own drawing in the tractor's tint, over a rim of the same
// drawing a size up in the tractor's green (an outline, never a round halo). Plain object like AttackLink: built on first use,
// Hide()/Destroy()ed by its owner, nothing allocated per frame.
public sealed class GrabbedShot
{
    static Sprite dot;
    GameObject root;
    SpriteRenderer body, rim;
    readonly Color tint;
    readonly int order;
    float size = .3f;
    public const float RimScale = 1.35f;

    public bool Visible { get; private set; }
    public Transform Root => root != null ? root.transform : null;
    public SpriteRenderer Body => body;
    public SpriteRenderer Rim => rim;

    public GrabbedShot(Color tint, int order) { this.tint = tint; this.order = order; }

    // A crisp 4 x 4 diamond, one world unit across: the drawing of a shot that had none of its own (tests' bare shots).
    static Sprite Dot()
    {
        if (dot != null) return dot;
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[16];
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                px[y * 4 + x] = (x == 0 || x == 3) && (y == 0 || y == 3) ? new Color32(255, 255, 255, 0) : new Color32(255, 255, 255, 255);
        tex.SetPixels32(px);
        tex.Apply(false, true);
        dot = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 4, 0, SpriteMeshType.FullRect);
        return dot;
    }

    void Build()
    {
        root = new GameObject("~grabbedShot");
        body = root.AddComponent<SpriteRenderer>();
        body.sortingOrder = order + 1;
        var r = new GameObject("Rim");
        r.transform.SetParent(root.transform, false);
        r.transform.localScale = Vector3.one * RimScale;
        rim = r.AddComponent<SpriteRenderer>();
        rim.sortingOrder = order;
        root.SetActive(false);
    }

    // `art`: the shot's own drawing (null: a small diamond), `scale` its world scale, `deg` its turn.
    public void Show(Sprite art, float scale, float deg, Vector2 at)
    {
        if (root == null) Build();
        var s = art != null ? art : Dot();
        body.sprite = rim.sprite = s;
        size = art != null ? scale : Mathf.Max(.2f, scale);
        var t = root.transform;
        t.position = at;
        t.rotation = Quaternion.Euler(0f, 0f, deg);
        t.localScale = Vector3.one * size;
        body.color = Color.Lerp(Color.white, tint, .6f);
        rim.color = new Color(tint.r * .55f, tint.g, tint.b * .7f, .85f);
        root.SetActive(true);
        Visible = true;
    }

    // `grip` 0..1: how far it is reeled in (the rim firms up as the tractor takes hold).
    public void Move(Vector2 at, float deg, float grip)
    {
        if (root == null || !Visible) return;
        var t = root.transform;
        t.position = at;
        t.rotation = Quaternion.Euler(0f, 0f, deg);
        var c = rim.color;
        c.a = Mathf.Lerp(.5f, .9f, grip);
        rim.color = c;
    }

    public void Hide()
    {
        Visible = false;
        if (root != null && root.activeSelf) root.SetActive(false);
    }

    public void Destroy()
    {
        Visible = false;
        if (root == null) return;
        if (Application.isPlaying) Object.Destroy(root); else Object.DestroyImmediate(root);
        root = null;
        body = rim = null;
    }
}
