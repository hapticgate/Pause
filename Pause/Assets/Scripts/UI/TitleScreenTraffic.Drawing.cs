using UnityEngine;
using UnityEngine.SceneManagement;

// Home-screen traffic, drawing: each ship's pose and sprites, trails, crash fx, debris and dizzy stars.
public partial class TitleScreenTraffic
{
    // ------------------------------------------------------------- drawing

    void Draw(Flyer f, float dt)
    {
        var spec = Depths[(int)f.layer];
        Vector2 dir = new Vector2(Mathf.Cos(f.heading), Mathf.Sin(f.heading));
        Vector2 perp = new Vector2(-dir.y, dir.x);
        float bob = Mathf.Sin(now * f.wobF + f.phase) * f.wobA;
        Vector2 p = f.pos + perp * bob;
        f.tr.position = new Vector3(p.x, p.y, 0f);

        // lean into the turn and narrow a touch (a 2D bank)
        float turn = Mathf.Clamp(f.turn, -2.5f, 2.5f);
        float lean = f.state == State.Dizzy || f.state == State.Plunge ? 0f : -turn * 5f;
        float bank = 1f - Mathf.Min(.1f, Mathf.Abs(turn) * .05f);

        // the hull's own flipbook (ShipHullArt): its idle loop, and its drawn
        // bank poses in a hard turn -- the same drawings the flying ship uses
        int column = ShipHullArt.IdleDrawingAt(now * ShipHullArt.TicksPerSecond + f.phase * 10f);
        if (!f.wind && f.state != State.Dizzy && f.state != State.Plunge && f.trick != Trick.Roll && Mathf.Abs(turn) > .9f)
            column = turn > 0f ? ShipHullArt.BankLeft : ShipHullArt.BankRight;
        int state = f.stricken ? ShipHullArt.States - 1 : 0;
        var drawing = ShipHullArt.Get(f.id, f.skin, state, column);
        // barrel roll, held on 2s, left or right (trickDir): the hull's roll frames (ShipHullArt.Roll), played
        // backward for a roll to the right; a hull without them squashes full width -> edge-on -> flipped -> back
        float rollAcross = 1f;
        bool rolled = false;
        if (f.trick == Trick.Roll && !f.wind)
        {
            int pose = Mathf.FloorToInt(f.trickT / (2f * Tick));
            float deg = pose * (2f * Tick) / .5f * 360f;
            rollAcross = Mathf.Cos(deg * Mathf.Deg2Rad);
            var frame = ShipHullArt.Roll(f.id, f.skin, state, ShipHullArt.RollFrameAt(deg, f.trickDir < 0f ? -1 : 1));
            if (frame != null) { drawing = frame; rolled = true; }
            else
            {
                bank = rollAcross;
                if (Mathf.Abs(bank) < .18f) bank = .18f * (bank < 0f ? -1f : 1f);
            }
        }
        if (drawing != null && f.hull.sprite != drawing) f.hull.sprite = drawing;
        RemountPlumes(f);
        // the plumes ride the nozzles across the roll
        if (rolled && f.boost != null)
            for (int i = 0, n = ShipExhaust.MountCount(f.id); i < n; i++)
            {
                var plume = f.boost.Find(ShipExhaust.NozzleName(i));
                if (plume == null) continue;
                Vector3 rest = ShipExhaust.MountAt(f.hull.sprite, f.id, i);
                plume.localPosition = new Vector3(rest.x * rollAcross, rest.y, rest.z);
            }
        float angle = f.heading * Mathf.Rad2Deg - 90f + lean + f.spin;
        float k = f.normScale * f.scale;
        k *= f.grow;
        if (f.wind)
        {
            // Spinners turn continuously, as ShipSpinDrift turns the player's
            // hull in play (same rate; gameplay doesn't change it on a boost).
            // No lean, bank, roll or squash-and-stretch on a spinning hull; a
            // dizzy tumble adds on top of the spin.
            f.hullSpin = Mathf.Repeat(f.hullSpin + SpinRate(f) * dt, 360f);
            angle = f.hullSpin + f.spin;
            f.tr.rotation = Quaternion.Euler(0f, 0f, angle);
            f.tr.localScale = new Vector3(k, k, 1f);
        }
        else
        {
            f.tr.rotation = Quaternion.Euler(0f, 0f, angle);
            f.tr.localScale = new Vector3(k * bank * f.stretchX, k * f.stretchY, 1f);
        }

        // front ships fade through the logo fast, and thin out over the menu
        float target = 1f;
        if (f.layer == Depth.Front && f.state != State.Plunge)
        {
            float ext = ReferenceHull * f.scale * .5f;
            if (Overlaps(logo, p, ext)) target = .18f;
            else if (Overlaps(menu, p, ext * .5f)) target = .55f;
        }
        f.alpha = Mathf.MoveTowards(f.alpha, target, 8f * dt);
        Color c = f.hull.color;
        if (c.a != f.alpha) { c = Color.white; c.a = f.alpha; f.hull.color = c; }

        if (f.boost != null)
        {
            float fl = f.wind ? 0f : f.flame * Mathf.Clamp01((f.alpha - .2f) / .6f);
            f.boost.localScale = new Vector3(fl, fl, 1f);
        }

        if (f.drift != null)
        {
            // boost drawings while it boosts or zips, cruise drawings otherwise;
            // the wake hides while it tumbles dizzy (no heading to trail) and
            // the whole drift fades out with a front ship crossing the logo
            var d = f.drift;
            d.boost = f.state == State.Boost || f.state == State.ZipIn || f.state == State.ZipOut;
            d.powered = f.alpha > .35f;
            d.headingDegrees = f.heading * Mathf.Rad2Deg - 90f;
            d.Step(dt);
            if (f.state == State.Dizzy && d.Wake != null) d.Wake.enabled = false;
        }

        if (f.trail != null)
        {
            Vector2 tail = p - dir * (ReferenceHull * f.scale * .45f);
            f.trail.hist[0] = new Vector3(tail.x, tail.y, 0f);
            f.trail.alpha = f.alpha;
        }
    }

    // A spinner hull's turn rate, degrees per second: gameplay's
    // (ShipSpinDrift.degreesPerSecond), the same cruising or boosting.
    public static float SpinRate(Flyer f)
    {
        return f.drift != null ? f.drift.degreesPerSecond : 0f;
    }

    // ---------------------------------------------------------------- trails

    void AttachTrail(Flyer f)
    {
        for (int i = 0; i < TrailPool; i++)
        {
            var t = trails[i];
            if (t.InUse) continue;
            t.owner = f;
            t.releasing = false;
            t.count = 1;
            t.clock = 0f;
            t.width = .11f * f.scale;
            Vector2 dir = new Vector2(Mathf.Cos(f.heading), Mathf.Sin(f.heading));
            Vector2 tail = f.pos - dir * (ReferenceHull * f.scale * .45f);
            for (int h = 0; h < t.hist.Length; h++) t.hist[h] = new Vector3(tail.x, tail.y, 0f);
            var spec = Depths[(int)f.layer];
            int order = spec.sortBase + f.slot * SortSlots;
            var mat = spec.haze && hazeMaterial != null ? hazeMaterial : spriteMaterial;
            for (int s = 0; s < Trail.Segments; s++)
            {
                Setup(t.outer[s], order, Red, mat);
                Setup(t.mid[s], order + 1, Amber, mat);
                Setup(t.core[s], order + 1, Bone, mat);
            }
            f.trail = t;
            return;
        }
    }

    static void Setup(SpriteRenderer r, int order, Color c, Material mat)
    {
        r.sortingOrder = order;
        r.color = c;
        if (mat != null) r.sharedMaterial = mat;
    }

    void ReleaseTrail(Flyer f)
    {
        var t = f.trail;
        f.trail = null;
        if (t == null) return;
        t.owner = null;
        t.releasing = true;
    }

    void TickTrails(float dt)
    {
        for (int i = 0; i < TrailPool; i++)
        {
            var t = trails[i];
            if (!t.InUse) continue;
            t.clock += dt;
            if (t.owner != null)
            {
                var h = t.hist;
                if ((h[0] - h[1]).sqrMagnitude >= Trail.Spacing * Trail.Spacing)
                {
                    for (int k = h.Length - 1; k > 1; k--) h[k] = h[k - 1];
                    h[1] = h[0];
                    if (t.count < h.Length) t.count++;
                }
            }
            else if (t.clock >= Tick)
            {
                // a released streak drops a segment a tick from the far end
                t.clock = 0f;
                t.count--;
                if (t.count <= 1)
                {
                    t.releasing = false;
                    for (int s = 0; s < Trail.Segments; s++) { t.outer[s].enabled = false; t.mid[s].enabled = false; t.core[s].enabled = false; }
                    continue;
                }
            }
            // length pulses a little frame to frame, as the art guide's streak does
            float pulse = (Mathf.FloorToInt(now / (2f * Tick)) & 1) == 0 ? 1f : .86f;
            for (int s = 0; s < Trail.Segments; s++)
            {
                bool on = s + 1 < t.count;
                float taper = 1f - s / (float)Trail.Segments;
                Vector3 a = t.hist[s], b = t.hist[s + 1];
                if (s == t.count - 2) b = Vector3.Lerp(a, b, pulse);
                Segment(t.outer[s], on, a, b, t.width * taper, t.alpha * .9f);
                Segment(t.mid[s], on, a, b, t.width * taper * .55f, t.alpha);
                Segment(t.core[s], on && s < Trail.Segments / 2, a, b, t.width * taper * .22f, t.alpha);
            }
        }
    }

    static void Segment(SpriteRenderer r, bool on, Vector3 a, Vector3 b, float width, float alpha)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (!on || len < .0005f || alpha < .05f) { r.enabled = false; return; }
        r.enabled = true;
        var t = r.transform;
        t.position = (a + b) * .5f;
        t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        t.localScale = new Vector3(len + width * .5f, width, 1f);
        Color c = r.color;
        if (c.a != alpha) { c.a = alpha; r.color = c; }
    }

    // ------------------------------------------------------------ crash fx

    // The impact frame: a white star with the ship's energy-coloured flash.
    void Impact(Vector2 at, Depth layer, float scale, int ship)
    {
        var spec = Depths[(int)layer];
        float size = .85f * scale;
        Color energy = WeaponStyleTable.For(ship).energy * spec.fxTint;
        PlayFx(FlipbookFx.Mode.Flash, at, size * 1.3f, ship, energy, spec.fxSort);
    }

    // TargetExplosion's metal blast (flash + ring + cel explosion), at the
    // Small size for a reference hull and scaled with the layer, plus the
    // hull breaking into four spinning pieces.
    void Explode(Flyer f, float sizeK)
    {
        var spec = Depths[(int)f.layer];
        float size = TargetExplosion.WorldSizeFor(TargetExplosion.Size.Small, TargetExplosion.Kind.Metal) * f.scale * sizeK;
        Vector2 at = f.pos;
        Color energy = WeaponStyleTable.For(f.id).energy * spec.fxTint;
        PlayFx(FlipbookFx.Mode.Flash, at, size * 1.15f, f.id, energy, spec.fxSort);
        PlayFx(FlipbookFx.Mode.Ring, at, size * 1.35f, f.id, energy, spec.fxSort + 1);
        LastExplosion = PlayFx(FlipbookFx.Mode.Explosion, at, size, f.id, spec.fxTint, spec.fxSort + 3);
        Explosions++;
        Debris(f, spec);
    }

    FlipbookFx PlayFx(FlipbookFx.Mode mode, Vector2 at, float size, int ship, Color color, int order)
    {
        var book = WeaponFx.Flipbook();
        book.Play(mode, new Vector3(at.x, at.y, 0f), size, ship, TargetExplosion.Kind.Metal, color, 1f, order);
        // Drive it here on unscaled time and keep it where it went off: its
        // own Update runs on gameplay time and drifts with the game world.
        for (int i = 0; i < fxCount; i++) if (fx[i] == book) return book;
        if (fxCount < FxTrack)
        {
            book.enabled = false;
            fx[fxCount++] = book;
        }
        return book;
    }

    void TickFx(float dt)
    {
        for (int i = fxCount - 1; i >= 0; i--)
        {
            var book = fx[i];
            if (book != null && book.Active)
            {
                Vector3 p = book.transform.position;
                book.Tick(dt);
                if (book.Active) { book.transform.position = p; continue; }
            }
            if (book != null) book.enabled = true;
            fx[i] = fx[--fxCount];
            fx[fxCount] = null;
        }
    }

    void Debris(Flyer f, DepthSpec spec)
    {
        var mat = spec.haze && hazeMaterial != null ? hazeMaterial : spriteMaterial;
        // the hull's own wreck drawing in this flight's skin, cut the way
        // the gameplay death cuts it (DeathCrash.CutFragments)
        var set = FragsFor(f);
        f.fragsBusyUntil = now + 1f;
        int count = set != null ? Mathf.Min(set.count, 6) : 0;
        int placed = 0;
        for (int i = 0; i < ShardPool && placed < count; i++)
        {
            var s = shards[i];
            if (s.on) continue;
            var sprite = set.sprites[placed];
            float ang = (placed * (360f / count) + 45f + Random.Range(-25f, 25f)) * Mathf.Deg2Rad + f.heading;
            s.vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(.9f, 1.7f) * Mathf.Sqrt(f.scale);
            s.spin = Random.Range(420f, 900f) * (Random.value < .5f ? -1f : 1f);
            s.age = 0f;
            s.life = Random.Range(.55f, .8f);
            s.size = Mathf.Abs(f.tr.localScale.y);
            s.on = true;
            s.sr.sprite = sprite;
            s.sr.sortingOrder = spec.fxSort + 2;
            if (mat != null) s.sr.sharedMaterial = mat;
            s.sr.color = Color.white;
            s.sr.enabled = sprite != null;
            s.sr.transform.rotation = f.tr.rotation;
            s.sr.transform.position = f.tr.TransformPoint(set.local[placed].x, set.local[placed].y, 0f);
            placed++;
        }
    }

    void TickShards(float dt)
    {
        for (int i = 0; i < ShardPool; i++)
        {
            var s = shards[i];
            if (!s.on) continue;
            s.age += dt;
            if (s.age >= s.life) { s.on = false; s.sr.enabled = false; continue; }
            var t = s.sr.transform;
            t.position += new Vector3(s.vel.x, s.vel.y, 0f) * dt;
            s.vel *= Mathf.Exp(-1.2f * dt);
            t.Rotate(0f, 0f, s.spin * dt);
            // shrink in held steps, cel style
            float k = s.age / s.life;
            float step = k < .5f ? 1f : k < .8f ? .7f : .4f;
            t.localScale = new Vector3(s.size * step, s.size * step, 1f);
        }
    }

    // --------------------------------------------------------- dizzy stars

    void AttachStars(Flyer f)
    {
        var spec = Depths[(int)f.layer];
        var mat = spec.haze && hazeMaterial != null ? hazeMaterial : spriteMaterial;
        int placed = 0;
        for (int i = 0; i < StarPool && placed < 3; i++)
        {
            var s = stars[i];
            if (s.owner != null) continue;
            s.owner = f;
            s.index = placed++;
            s.sr.sprite = WeaponArt.ExplosionFlash(1);
            s.sr.color = Amber;
            s.sr.sortingOrder = spec.sortBase + f.slot * SortSlots + 4;
            if (mat != null) s.sr.sharedMaterial = mat;
            s.sr.enabled = s.sr.sprite != null;
        }
    }

    void ReleaseStars(Flyer f)
    {
        for (int i = 0; i < StarPool; i++)
            if (stars[i].owner == f) { stars[i].owner = null; stars[i].sr.enabled = false; }
    }

    void TickStars(float dt)
    {
        for (int i = 0; i < StarPool; i++)
        {
            var s = stars[i];
            if (s.owner == null) continue;
            var f = s.owner;
            float r = ReferenceHull * f.scale * .55f;
            // orbit stepped on 2s so it reads as drawn, not tweened
            float t = Mathf.Floor(now / (2f * Tick)) * (2f * Tick);
            float a = t * 7f + s.index * 2.094f;
            var tr = s.sr.transform;
            tr.position = new Vector3(f.pos.x + Mathf.Cos(a) * r, f.pos.y + r * .5f + Mathf.Sin(a) * r * .45f, 0f);
            float size = .2f * f.scale * ((Mathf.FloorToInt(now / (3f * Tick)) + s.index) % 2 == 0 ? 1f : .7f);
            tr.localScale = new Vector3(size, size, 1f);
        }
    }
}
