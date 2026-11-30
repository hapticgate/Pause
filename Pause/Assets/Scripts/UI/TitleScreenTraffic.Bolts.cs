using UnityEngine;
using UnityEngine.UI;

// Home-screen traffic, combat: targeting (who a shot may hit), bolts and the attack drawings.
public partial class TitleScreenTraffic
{
    // ---------------------------------------------------------- targeting

    // Only ships on the shooter's own depth layer can be hit.
    bool Shootable(Flyer t, Depth layer, Flyer exclude)
    {
        return t != null && t != exclude && t.active && t.layer == layer && t.state != State.Plunge &&
               t.state != State.ZipIn && Overlaps(view, t.pos, -.1f);
    }

    bool Shootable(Flyer t, Flyer by) { return by != null && Shootable(t, by.layer, by); }

    Flyer Nearest(Flyer by, Vector2 from, float reach, bool aheadFirst)
    {
        Flyer best = null;
        float bestD = reach * reach;
        Vector2 fwd = Dir(by.heading);
        for (int i = 0; i < pool.Length; i++)
        {
            var t = pool[i];
            if (!Shootable(t, by)) continue;
            Vector2 d = t.pos - from;
            float score = d.sqrMagnitude;
            if (aheadFirst && Vector2.Dot(d, fwd) < 0f) score *= 2.5f;
            if (score < bestD) { bestD = score; best = t; }
        }
        return best;
    }

    Flyer NearestUnhit(Ult u, Vector2 from, float reach)
    {
        Flyer best = null;
        float bestD = reach * reach;
        for (int i = 0; i < pool.Length; i++)
        {
            var t = pool[i];
            if (!Shootable(t, u.owner)) continue;
            bool hit = false;
            for (int k = 0; k < u.hitCount; k++) if (u.hit[k] == t) { hit = true; break; }
            if (hit) continue;
            float d = (t.pos - from).sqrMagnitude;
            if (d < bestD) { bestD = d; best = t; }
        }
        return best;
    }

    // Fills `picks` with up to n distinct targets, nearest first.
    int Pick(Flyer by, Vector2 from, float reach, int n)
    {
        int count = 0;
        n = Mathf.Min(n, picks.Length);
        while (count < n)
        {
            Flyer best = null;
            float bestD = reach * reach;
            for (int i = 0; i < pool.Length; i++)
            {
                var t = pool[i];
                if (!Shootable(t, by)) continue;
                bool taken = false;
                for (int k = 0; k < count; k++) if (picks[k] == t) { taken = true; break; }
                if (taken) continue;
                float d = (t.pos - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = t; }
            }
            if (best == null) break;
            picks[count++] = best;
        }
        for (int k = count; k < picks.Length; k++) picks[k] = null;
        return count;
    }

    static float SegmentDistanceSq(Vector2 a, Vector2 b, Vector2 p)
    {
        Vector2 ab = b - a;
        float len2 = ab.sqrMagnitude;
        float t = len2 > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
        return (a + ab * t - p).sqrMagnitude;
    }

    Flyer FirstAlong(Depth layer, Flyer exclude, Vector2 a, Vector2 b, float radius)
    {
        Flyer best = null;
        float bestT = float.MaxValue;
        for (int i = 0; i < pool.Length; i++)
        {
            var t = pool[i];
            if (!Shootable(t, layer, exclude)) continue;
            float r = radius + t.radius;
            if (SegmentDistanceSq(a, b, t.pos) > r * r) continue;
            float along = (t.pos - a).sqrMagnitude;
            if (along < bestT) { bestT = along; best = t; }
        }
        return best;
    }

    void KillInLine(Flyer by, Vector2 nose, Vector2 d, float len, float half)
    {
        Vector2 end = nose + d * len;
        for (int i = 0; i < pool.Length; i++)
        {
            var t = pool[i];
            if (!Shootable(t, by)) continue;
            float r = half + t.radius * .5f;
            if (Vector2.Dot(t.pos - nose, d) < -.2f) continue;
            if (SegmentDistanceSq(nose, end, t.pos) <= r * r) ShootDown(t, d, by.id, by.layer);
        }
    }

    void KillInCone(Flyer by, Vector2 origin, Vector2 d, float range, float halfAngle)
    {
        for (int i = 0; i < pool.Length; i++)
        {
            var t = pool[i];
            if (!Shootable(t, by)) continue;
            Vector2 to = t.pos - origin;
            float dist = to.magnitude;
            if (dist > range + t.radius) continue;
            float slack = dist > t.radius ? Mathf.Asin(Mathf.Clamp01(t.radius / dist)) * Mathf.Rad2Deg : 180f;
            if (Vector2.Angle(d, to) <= halfAngle + slack) ShootDown(t, d, by.id, by.layer);
        }
    }

    void KillInRadius(Flyer by, Vector2 at, float r0)
    {
        for (int i = 0; i < pool.Length; i++)
        {
            var t = pool[i];
            if (!Shootable(t, by)) continue;
            float r = r0 + t.radius;
            if ((t.pos - at).sqrMagnitude <= r * r) ShootDown(t, (t.pos - by.pos).normalized, by.id, by.layer);
        }
    }

    // --------------------------------------------------------------- bolts

    Bolt Launch(Flyer by, BoltKind kind, Vector2 at, Vector2 dir, float speed, float radius, float size, Flyer target)
    {
        Bolt b = null;
        for (int i = 0; i < BoltPool; i++) if (!bolts[i].on) { b = bolts[i]; break; }
        if (b == null) return null;   // over the cap: this shot just isn't fired
        b.on = true;
        b.kind = kind;
        b.ship = by.id;
        b.layer = by.layer;
        b.owner = by;
        b.target = target;
        b.pos = at;
        b.dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.up;
        b.speed = speed;
        b.radius = radius;
        b.size = size;
        b.scale = by.scale;
        b.age = b.travelled = 0f;
        b.hops = 0;
        b.maxHops = 1;
        b.range = by.id > 0 ? ShipLoadoutTable.For(by.id).range * .7f * by.scale : 3f;
        b.burst = ShipLoadoutTable.For(by.id).width * .7f * by.scale;
        b.stopY = float.MinValue;
        var spec = Depths[(int)by.layer];
        var mat = LayerMaterial(by.layer);
        b.body.sortingOrder = spec.fxSort + 2;
        b.body.color = spec.fxTint;
        if (mat != null) b.body.sharedMaterial = mat;
        b.body.sprite = ShipFxArt.AttackLoop(b.ship, 0);
        b.body.enabled = b.body.sprite != null;
        DrawBolt(b);
        return b;
    }

    void TickBolts(float dt)
    {
        for (int i = 0; i < BoltPool; i++)
        {
            var b = bolts[i];
            if (!b.on) continue;
            b.age += dt;
            Vector2 from = b.pos;
            if (b.target != null && (!b.target.active || b.target.layer != b.layer || b.target.state == State.Plunge)) b.target = null;
            if (b.kind == BoltKind.Homing && b.target != null)
                b.dir = PowerFx.SteerHeading(b.dir, b.target.pos - from, 420f, dt);
            Vector2 to = from + b.dir * b.speed * dt;
            b.travelled += b.speed * dt;
            b.pos = to;

            // the shooter may have gone (or flown again elsewhere): the shot
            // keeps its own layer and only spares the ship that fired it
            var owner = b.owner != null && b.owner.active && b.owner.layer == b.layer ? b.owner : null;
            switch (b.kind)
            {
                case BoltKind.Javelin:
                    for (int k = 0; k < pool.Length; k++)
                    {
                        var t = pool[k];
                        if (!Shootable(t, b.layer, owner)) continue;
                        if (Mathf.Abs(t.pos.x - to.x) > b.radius + t.radius * .5f) continue;
                        if (t.pos.y - t.radius > from.y || t.pos.y + t.radius < to.y) continue;
                        ShootDown(t, Vector2.down, b.ship, b.layer);
                    }
                    if (to.y <= b.stopY)
                    {
                        Vector2 land = new Vector2(to.x, b.stopY);
                        Play(FxSource.Burst, b.ship, land, Vector3.one * 1.1f * b.scale, 0f, ShipFxArt.BurstTicks, false, 0f, null, 0f, b.layer, 3);
                        FinishBolt(b, false);
                        continue;
                    }
                    break;
                default:
                    {
                        var hit = FirstAlong(b.layer, owner, from, to, b.radius);
                        if (hit != null) { ShootDown(hit, b.dir, b.ship, b.layer); FinishBolt(b, true); continue; }
                    }
                    break;
            }
            if (!Overlaps(view, to, 1f) || b.age > 4f) { FinishBolt(b, false); continue; }
            DrawBolt(b);
        }
    }

    Flyer NearestOn(Depth layer, Flyer exclude, Vector2 from, float reach)
    {
        Flyer best = null;
        float bestD = reach * reach;
        for (int i = 0; i < pool.Length; i++)
        {
            var t = pool[i];
            if (!Shootable(t, layer, exclude)) continue;
            float d = (t.pos - from).sqrMagnitude;
            if (d < bestD) { bestD = d; best = t; }
        }
        return best;
    }

    void FinishBolt(Bolt b, bool hit)
    {
        if (hit)
            Play(FxSource.Burst, b.ship, b.pos, Vector3.one * .5f * b.scale, 0f, ShipFxArt.BurstTicks, false, 0f, null, 0f, b.layer, 4);
        b.on = false;
        b.owner = b.target = null;
        b.body.enabled = false;
    }

    // The shot is its ship's own attack strip (cells 0-7: the body with its light tail, drawn pointing up).
    void DrawBolt(Bolt b)
    {
        var sprite = ShipFxArt.AttackLoop(b.ship, Mathf.FloorToInt(b.age * 24f));
        if (sprite != null && b.body.sprite != sprite) b.body.sprite = sprite;
        var t = b.body.transform;
        t.position = new Vector3(b.pos.x, b.pos.y, 0f);
        t.localScale = new Vector3(b.size, b.size, 1f);
        t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.dir.y, b.dir.x) * Mathf.Rad2Deg - 90f);
    }

    // ----------------------------------------------------- attack drawings

    Fx Play(FxSource src, int ship, Vector2 at, Vector3 scale, float angle, int[] ticks, bool loop, float life,
            Flyer follow, float along, Depth layer, int sortOffset, ShipFxArt.UltimatePart part = ShipFxArt.UltimatePart.Main)
    {
        Fx e = null;
        for (int i = 0; i < FxPool; i++) if (!fxs[i].on) { e = fxs[i]; break; }
        if (e == null) return null;
        var spec = Depths[(int)layer];
        e.on = true;
        e.src = src;
        e.part = part;
        e.ship = ship;
        e.ticks = ticks;
        e.loop = loop;
        e.life = life;
        e.clock = 0f;
        e.frame = 0;
        e.follow = follow;
        e.along = along;
        e.angleOff = follow != null ? angle - (follow.heading * Mathf.Rad2Deg - 90f) : 0f;
        e.tint = spec.fxTint;
        var mat = LayerMaterial(layer);
        if (mat != null) e.sr.sharedMaterial = mat;
        e.sr.sortingOrder = spec.fxSort + sortOffset;
        e.sr.color = e.tint;
        var t = e.sr.transform;
        t.position = new Vector3(at.x, at.y, 0f);
        t.rotation = Quaternion.Euler(0f, 0f, angle);
        t.localScale = scale;
        ApplyFx(e);
        Follow(e);
        e.sr.enabled = e.sr.sprite != null;
        return e;
    }

    void ApplyFx(Fx e)
    {
        // the same strips gameplay draws (ShipFxArt.UltimateCell is the one table)
        Sprite s = ShipFxArt.UltimateCell(e.ship, e.part, e.src == FxSource.Burst, e.frame);
        if (s != null && e.sr.sprite != s) e.sr.sprite = s;
    }

    void Follow(Fx e)
    {
        var f = e.follow;
        if (f == null) return;
        Vector2 p = f.pos + Dir(f.heading) * e.along;
        var t = e.sr.transform;
        t.position = new Vector3(p.x, p.y, 0f);
        t.rotation = Quaternion.Euler(0f, 0f, f.heading * Mathf.Rad2Deg - 90f + e.angleOff);
    }

    void StopFx(Fx e)
    {
        e.on = false;
        e.follow = null;
        e.sr.enabled = false;
    }

    void TickAttackFx(float dt)
    {
        for (int i = 0; i < FxPool; i++)
        {
            var e = fxs[i];
            if (!e.on) continue;
            if (e.follow != null && !e.follow.active) { StopFx(e); continue; }
            e.clock += dt;
            if (e.life > 0f && e.clock >= e.life) { StopFx(e); continue; }
            int f = WeaponArt.FrameAt(e.ticks, e.clock, e.loop);
            if (!e.loop && f >= e.ticks.Length) { StopFx(e); continue; }
            if (f != e.frame) { e.frame = f; ApplyFx(e); }
            Follow(e);
            if (e.life > 0f)
            {
                float left = 1f - e.clock / e.life;
                var c = e.tint;
                c.a *= left > .2f ? 1f : left > .1f ? .6f : .3f;
                if (e.sr.color != c) e.sr.color = c;
            }
        }
    }
}
