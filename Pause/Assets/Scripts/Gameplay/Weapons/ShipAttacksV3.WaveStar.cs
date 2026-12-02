using UnityEngine;

// ShipAttackRunner's v3 main attacks, continued from ShipAttacksV3.cs (heat wave, boomerang star).

public partial class ShipAttackRunner
{
    // -------------------------------------------------------- heat wave

    void StepWave(AttackRun run, AttackV3 v)
    {
        var l = run.loadout;
        int waves = Mathf.Clamp(l.shots, 1, 2);
        Rect view = ShipTargets.View();
        bool bounded = view.width < 100f;
        float left = bounded ? view.xMin : transform.position.x - 3f;
        float width = bounded ? view.width : 6f;
        float top = bounded ? view.yMax : v.y0 + 12f;
        float band = Mathf.Max(.2f, l.width);
        float segW = width / WaveSegments;
        float w = 1f / waves;
        int kills = 0;
        ShipTargets.Collect(targets);
        int done = 0;
        for (int k = 0; k < waves; k++)
        {
            float start = k * l.duration;
            if (run.t < start) continue;
            if (v.phase[k] == 2) { done++; continue; }
            float y = v.y0 + (run.t - start) * l.speed;
            if (v.phase[k] == 0)
            {
                v.phase[k] = 1;
                for (int j = 0; j < WaveSegments; j++)
                    v.fx[k * WaveSegments + j] = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship,
                        new Vector3(left + (j + .5f) * segW, y, 0f), new Vector3(segW * 1.3f, band * 2.4f, 1f), 0f,
                        ShipFxArt.LoopTicks, true, 0f, null, Vector3.zero, 69).Owned(run);
            }
            for (int j = 0; j < WaveSegments; j++)
            {
                var s = v.fx[k * WaveSegments + j];
                if (s != null && s.Active && s.Run == run) s.transform.position = new Vector3(left + (j + .5f) * segW, y, 0f);
            }
            var list = k == 0 ? run.hit : v.hit2;
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t == null || !t.isActiveAndEnabled || list.Contains(t.gameObject)) continue;
                Vector3 p = t.transform.position;
                if (p.y - t.Radius > y + band * .5f || p.y + t.Radius < v.y0) continue;   // not reached yet / behind the ship
                list.Add(t.gameObject);
                Burst(run, new Vector3(p.x, Mathf.Min(p.y, y), 0f), .7f);
                float damage = ShipTargets.IsBossTarget(t)
                    ? ShipWeaponUpgrades.SolarWaveBossHearts[Mathf.Clamp(l.weaponLevel, 0, ShipWeaponUpgrades.MaxLevel)] / waves : w;
                if (ShipAttackHits.Hit(t.gameObject, ship, damage, ref run.budget, HitKind.Ultimate)) kills++;
            }
            if (y - band > top + .3f)
            {
                v.phase[k] = 2;
                done++;
                for (int j = 0; j < WaveSegments; j++)
                {
                    var s = v.fx[k * WaveSegments + j];
                    if (s != null && s.Active && s.Run == run) s.Stop();
                    v.fx[k * WaveSegments + j] = null;
                }
            }
        }
        if (done >= waves) run.active = false;
    }

    // ---------------------------------------------------- boomerang star

    // Seconds one throw takes: the ellipse's length over the star's speed.
    public static float StarSeconds(ShipLoadout l)
    {
        float b = l.range * .5f;
        float perimeter = 2f * Mathf.PI * Mathf.Sqrt((StarHalfWidth * StarHalfWidth + b * b) * .5f);
        return perimeter / Mathf.Max(1f, l.speed);
    }

    // How many stars this loadout throws.
    public static int StarCount(ShipLoadout l) { return Mathf.Clamp(l.shots, StarMin, StarMax); }

    // Where star `side` (+1 / -1) is at fraction u of its throw, relative to the nose: out along one
    // side of the ellipse to the range, back along the other to the ship.
    public static Vector3 StarOffset(ShipLoadout l, float side, float u)
    {
        return StarPath(l, 0, u, side);
    }

    // Star k's offset from its own origin (nose for a front star, tail for a rear one) at fraction u.
    public static Vector3 StarPath(ShipLoadout l, int k, float u) { return StarPath(l, k, u, StarSide[k]); }

    static Vector3 StarPath(ShipLoadout l, int k, float u, float side)
    {
        float th = u * 2f * Mathf.PI, b = l.range * .5f * StarTall[k];
        return new Vector3(side * StarHalfWidth * StarWide[k] * Mathf.Sin(th), StarDir[k] * (b - b * Mathf.Cos(th)), 0f);
    }

    public static bool StarIsRear(int k) { return StarDir[k] < 0f; }

    // The ship's tail: a hull length behind the nose (the nose offset is the half length).
    Vector3 StarOrigin(int k)
    {
        Vector3 nose = Nose;
        return StarIsRear(k) ? nose - Vector3.up * (noseOffset * 1.8f) : nose;
    }

    // Keeps a star in the visible lane: inside the view and the rails (LaneMetrics), never off screen.
    public static Vector3 StarClamp(Vector3 p, Rect view)
    {
        if (view.width >= 100f) return p;
        float half = LaneMetrics.InnerEdge;
        float xMin = view.xMin + StarEdge, xMax = view.xMax - StarEdge;
        if (half > 1f) { xMin = Mathf.Max(xMin, -half + StarEdge); xMax = Mathf.Min(xMax, half - StarEdge); }
        if (xMin > xMax) xMin = xMax = view.center.x;
        p.x = Mathf.Clamp(p.x, xMin, xMax);
        p.y = Mathf.Clamp(p.y, view.yMin + StarEdge, view.yMax - StarEdge);
        return p;
    }

    void StepStars(AttackRun run, AttackV3 v)
    {
        var l = run.loadout;
        float u = Mathf.Clamp01(run.t / StarSeconds(l));
        int leg = u < .5f ? 0 : 1;
        Rect view = ShipTargets.View();
        ShipTargets.Collect(targets);
        int kills = 0;
        for (int j = 0; j < v.count; j++)
        {
            var list = v.starHit[j * 2 + leg];   // each target once per star per leg
            Vector3 prev = v.pos[j];
            Vector3 now = StarClamp(StarOrigin(j) + StarPath(l, j, u), view);
            v.pos[j] = now;
            if (v.fx[j] != null && v.fx[j].Active && v.fx[j].Run == run) v.fx[j].transform.position = now;
            HostileShots.ShootDownAlong(prev, now, StarRadius);
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t == null || !t.isActiveAndEnabled || list.Contains(t.gameObject)) continue;
                float along;
                if (!SegmentHits(prev, now, t.transform.position, StarRadius + t.Radius * .7f, out along)) continue;
                list.Add(t.gameObject);
                Burst(run, t.transform.position, .6f);
                UltimateAudio.Hit(ship, "hit");
                if (ShipAttackHits.Hit(t.gameObject, ship, .5f, ref run.budget, HitKind.Ultimate)) kills++;
            }
        }
        if (u >= 1f)
        {
            v.Release();
            run.active = false;
        }
    }
}
