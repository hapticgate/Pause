using UnityEngine;
using UnityEngine.UI;

// Home-screen traffic, combat: shoot-downs and wrecks, ships diving into the logo and the menu buttons,
// and the buttons' cel wobble.
public partial class TitleScreenTraffic
{
    // ------------------------------------------------------- shoot-downs

    // `ship` fired the shot, from `layer`.
    void ShootDown(Flyer victim, Vector2 dir, int ship, Depth layer, bool allowCareen = true)
    {
        if (victim == null || !victim.active || victim.state == State.Plunge) return;
        ShootDowns++;
        if (layer != victim.layer) CrossLayerKills++;   // can't happen; the tests watch it
        var spec = Depths[(int)victim.layer];
        PlayFx(FlipbookFx.Mode.WeaponImpact, victim.pos, .75f * victim.scale, ship, spec.fxTint, spec.fxSort + 4);
        if (pursuerA == victim || pursuerB == victim) EndPursuit();

        // now and then the stricken ship careens into the logo or a button
        if (allowCareen && victim.layer != Depth.Back && plunger == null && now >= nextPlungeAt - plungeInterval.x * .5f &&
            Random.value < StrickenPlungeChance && StartPlunge(victim, true))
        {
            nextPlungeAt = Mathf.Max(nextPlungeAt, now + plungeInterval.x * .6f);
            return;
        }

        if (!Wreck(victim, dir))
        {
            Explode(victim, .9f);
            Pops++;
        }
        Retire(victim);
        nextSpawnAt[(int)victim.layer] = Mathf.Max(nextSpawnAt[(int)victim.layer], now + respawnDelay.x);
    }

    // The hull's wreck fragments fly off on arcs into the screen's side
    // walls (DeathCrash's flight, on this layer and scale).
    bool Wreck(Flyer f, Vector2 dir)
    {
        if (ActiveWrecks >= MaxWrecks) return false;
        var set = FragsFor(f);
        if (set == null || set.count <= 0) return false;
        int free = 0;
        for (int i = 0; i < PiecePool; i++) if (!pieces[i].on) free++;
        if (free < set.count) return false;

        wreckGroup++;
        Wrecks++;
        f.fragsBusyUntil = now + 3f;
        var spec = Depths[(int)f.layer];
        var mat = LayerMaterial(f.layer);
        float s = f.scale;
        int mainSide = Mathf.Abs(dir.x) > .25f ? (dir.x < 0f ? -1 : 1) : (f.pos.x < view.center.x ? -1 : 1);
        Vector3 scale = new Vector3(Mathf.Abs(f.tr.localScale.x), Mathf.Abs(f.tr.localScale.y), 1f);
        float worldScale = Mathf.Max(scale.x, scale.y);
        int k = 0;
        for (int i = 0; i < PiecePool && k < set.count; i++)
        {
            var p = pieces[i];
            if (p.on) continue;
            Vector3 start3 = f.tr.TransformPoint(set.local[k].x, set.local[k].y, 0f);
            Vector2 start = start3;
            Vector2 outward = start - f.pos;
            if (outward.sqrMagnitude < 1e-6f) outward = Random.insideUnitCircle;
            outward.Normalize();
            bool main = k == set.main;
            int side = main ? mainSide
                     : Mathf.Abs(outward.x) < .2f || Random.value < .3f ? (Random.value < .5f ? -1 : 1)
                     : outward.x < 0f ? -1 : 1;
            p.on = true; p.landed = false; p.fall = false; p.main = main;
            p.group = wreckGroup; p.side = side; p.layer = f.layer; p.ship = f.id;
            p.radius = Mathf.Max(.03f, set.radius[k] * worldScale);
            p.start = start;
            float inset = Mathf.Clamp(p.radius * .35f, .02f, .12f);
            float y = Mathf.Clamp(start.y + Random.Range(-1.4f, 1f) * s, safe.yMin + .5f, safe.yMax - .5f);
            p.target = new Vector2(side > 0 ? view.xMax - inset : view.xMin + inset, y);
            Vector2 mid = Vector2.Lerp(start, p.target, .35f);
            p.control = new Vector2(mid.x + outward.x * .4f * s, Mathf.Min(Mathf.Max(start.y, y) + Random.Range(.4f, 1.1f) * s, view.yMax - .3f));
            p.delay = main ? .04f : Random.Range(0f, .18f);
            p.dur = main ? Random.Range(.72f, .9f) : Random.Range(.5f, .82f);
            p.spin = (Random.value < .5f ? -1f : 1f) * (main ? Random.Range(240f, 420f) : Random.Range(480f, 1080f));
            p.t = 0f; p.emit = Random.Range(0f, .03f);
            p.angle = f.tr.eulerAngles.z;
            p.baseScale = scale;
            p.sr.sprite = set.sprites[k];
            p.sr.color = Color.white * spec.fxTint;
            p.sr.sortingOrder = spec.fxSort + 2 + (main ? 1 : 0);
            if (mat != null) p.sr.sharedMaterial = mat;
            p.sr.enabled = p.sr.sprite != null;
            var t = p.sr.transform;
            t.position = start3;
            t.rotation = Quaternion.Euler(0f, 0f, p.angle);
            t.localScale = scale;
            k++;
        }
        PeakWrecks = Mathf.Max(PeakWrecks, ActiveWrecks);
        // the blast where it was hit, sparks off the hull
        float size = TargetExplosion.WorldSizeFor(TargetExplosion.Size.Small, TargetExplosion.Kind.Metal) * s * .8f;
        PlayFx(FlipbookFx.Mode.Flash, f.pos, size * 1.15f, f.id, WeaponStyleTable.For(f.id).energy * spec.fxTint, spec.fxSort);
        for (int i = 0; i < 5; i++)
            Emit(ShipDamageFx.RowSpark, f.pos, Random.insideUnitCircle.normalized * Random.Range(1.2f, 2.4f) * Mathf.Sqrt(s),
                 Random.Range(.2f, .32f), .09f * s, .04f * s, -5f, 0f, 1.5f, spec.fxTint, spec.fxSort + 4, f.layer);
        return true;
    }

    void TickPieces(float dt)
    {
        for (int i = 0; i < PiecePool; i++)
        {
            var p = pieces[i];
            if (!p.on) continue;
            p.t += dt;
            if (p.fall) { Tumble(p, dt); continue; }
            if (!p.landed) FlyPiece(p, dt);
            else StickPiece(p, dt);
        }
    }

    void FlyPiece(Piece p, float dt)
    {
        float t = p.t - p.delay;
        var tr = p.sr.transform;
        if (t < 0f) return;
        float u = Mathf.Clamp01(t / p.dur);
        float e = u * (.55f + .45f * u);   // speeds up into the wall
        Vector2 a = Vector2.Lerp(p.start, p.control, e), b = Vector2.Lerp(p.control, p.target, e);
        Vector2 pos = Vector2.Lerp(a, b, e);
        tr.position = new Vector3(pos.x, pos.y, 0f);
        p.angle += p.spin * dt;
        tr.rotation = Quaternion.Euler(0f, 0f, p.angle);
        var spec = Depths[(int)p.layer];
        p.emit -= dt;
        if (p.emit <= 0f)
        {
            p.emit = p.main ? .035f : .06f;
            Emit(ShipDamageFx.RowSmoke, pos, Random.insideUnitCircle * .2f + new Vector2(0f, .15f), Random.Range(.4f, .6f),
                 (p.main ? .1f : .07f) * Mathf.Sqrt(p.baseScale.x * 2f), (p.main ? .24f : .16f), 0f, Random.Range(-60f, 60f), .8f,
                 new Color(.52f, .48f, .58f, .8f) * spec.fxTint, spec.fxSort + 1, p.layer);
            if (Random.value < .35f)
                Emit(ShipDamageFx.RowSpark, pos, Random.insideUnitCircle * 1.4f, Random.Range(.14f, .24f), .08f, .035f, -4f, 0f,
                     1f, spec.fxTint, spec.fxSort + 4, p.layer);
        }
        if (u >= 1f) Land(p);
    }

    void Land(Piece p)
    {
        p.landed = true;
        p.landedAt = p.t;
        WallImpacts++;
        float edge = p.side > 0 ? view.xMax : view.xMin;
        if (Mathf.Abs(p.target.x - edge) > .3f) WallImpactsOffEdge++;
        Vector2 contact = new Vector2(edge, p.target.y);
        var spec = Depths[(int)p.layer];
        float k = Mathf.Sqrt(p.baseScale.x * 2.5f);
        if (p.main)
        {
            PlayFx(FlipbookFx.Mode.Flash, contact, .55f * k, p.ship, WeaponStyleTable.For(p.ship).energy * spec.fxTint, spec.fxSort + 3);
            PlayFx(FlipbookFx.Mode.Ring, contact, .7f * k, p.ship, WeaponStyleTable.For(p.ship).energy * spec.fxTint, spec.fxSort + 3);
        }
        int sparks = p.main ? 7 : 4;
        for (int s = 0; s < sparks; s++)
        {
            var d = new Vector2(-p.side * Random.Range(.35f, 1f), Random.Range(-.8f, 1f)).normalized;
            Emit(ShipDamageFx.RowSpark, contact, d * Random.Range(1.4f, 3f) * k * .6f, Random.Range(.22f, .4f), .1f * k * .6f, .04f,
                 -7f, 0f, 1.2f, spec.fxTint, spec.fxSort + 4, p.layer);
        }
        Emit(ShipDamageFx.RowScrap, contact, new Vector2(-p.side * Random.Range(.3f, 1f), Random.Range(.3f, 1.2f)),
             Random.Range(.45f, .7f), .08f * k * .6f, .07f, -6f, Random.Range(-720f, 720f), .5f, spec.fxTint, spec.fxSort + 4, p.layer);
        Emit(ShipDamageFx.RowSmoke, contact, new Vector2(-p.side * Random.Range(.1f, .35f), Random.Range(.15f, .4f)),
             Random.Range(.5f, .8f), .12f, p.main ? .34f : .24f, 0f, Random.Range(-40f, 40f), 1f,
             new Color(.6f, .56f, .64f, .85f) * spec.fxTint, spec.fxSort + 1, p.layer);
    }

    // Stuck on the wall: crumples against it, holds, fades (DeathCrash's beat).
    void StickPiece(Piece p, float dt)
    {
        float s = p.t - p.landedAt;
        float k = Mathf.Clamp01(s / DeathCrash.Crumple);
        float squash = Mathf.Sin(k * Mathf.PI) * .3f;
        float rest = k >= 1f ? .12f : 0f;
        var tr = p.sr.transform;
        tr.localScale = new Vector3(p.baseScale.x * (1f - squash - rest), p.baseScale.y * (1f + squash * .45f), 1f);
        const float Hold = .35f, Fade = .45f;
        float alpha = s < Hold ? 1f : 1f - (s - Hold) / Fade;
        if (alpha <= 0f) { p.on = false; p.sr.enabled = false; return; }
        var tint = Depths[(int)p.layer].fxTint;
        var c = Color.Lerp(new Color(.55f, .5f, .55f, 1f), Color.white, alpha) * tint;
        c.a = alpha * tint.a;
        p.sr.color = c;
    }

    // A piece knocked off something (the logo, a button, a plain pop):
    // ballistic, spinning, gone in its life.
    void Tumble(Piece p, float dt)
    {
        if (p.t >= p.life) { p.on = false; p.sr.enabled = false; return; }
        p.vel.y += p.gravity * dt;
        var tr = p.sr.transform;
        Vector3 pos = tr.position + new Vector3(p.vel.x, p.vel.y, 0f) * dt;
        tr.position = pos;
        p.angle += p.spin * dt;
        tr.rotation = Quaternion.Euler(0f, 0f, p.angle);
        float k = p.t / p.life;
        float a = k < .6f ? 1f : k < .8f ? .6f : .3f;   // stepped fade, cel style
        var c = Color.white;
        c.a = a;
        p.sr.color = c;
    }

    // ------------------------------------------------- logo / button crashes

    void MaybePlunge()
    {
        if (EliteBusy || now < nextPlungeAt) return;
        if (plunger != null) { nextPlungeAt = now + 1f; return; }
        Flyer best = null;
        float bestD = float.MaxValue;
        for (int i = 0; i < pool.Length; i++)
        {
            var f = pool[i];
            if (!f.active || f.layer == Depth.Back || f.state != State.Cruise || f.zoomer || f.ulting || f.trick != Trick.None) continue;
            if (!InsideSafe(f.pos, .6f)) continue;
            float d = logo.width > 0f ? (f.pos - logo.center).sqrMagnitude : 0f;
            d *= Random.Range(.6f, 1.4f);
            if (d < bestD) { bestD = d; best = f; }
        }
        if (best != null && StartPlunge(best, false))
            nextPlungeAt = now + Random.Range(plungeInterval.x, plungeInterval.y);
        else nextPlungeAt = now + 1f;
    }

    // Sends f diving into the logo (or a button). False when there is
    // nothing to hit on this screen.
    // target: -2 pick (logo or a button), -1 the logo, else that button.
    public bool StartPlunge(Flyer f, bool stricken, int target = -2)
    {
        if (f == null || !f.active || plunger != null) return false;
        int into = -1;
        bool logoOk = logo.width > .2f && logo.height > .1f;
        int live = 0;
        for (int i = 0; i < buttons.Length; i++) if (ButtonLive(i)) live++;
        if (!logoOk && live == 0) return false;
        if (target >= 0 && target < buttons.Length && ButtonLive(target)) into = target;
        else if (target == -1 && logoOk) into = -1;
        else if (live > 0 && (!logoOk || Random.value < .4f))
        {
            int pick = Random.Range(0, live);
            for (int i = 0; i < buttons.Length; i++)
                if (ButtonLive(i) && pick-- == 0) { into = i; break; }
        }
        Vector2 at;
        if (into < 0)
        {
            // into the lettering, not the logo's glow margin
            Rect r = LogoLetters;
            at = new Vector2(r.center.x + Random.Range(-.3f, .3f) * r.width, r.center.y + Random.Range(-.15f, .15f) * r.height);
        }
        else
        {
            // into the end of the button's word, the side it comes from
            Rect r = LabelRect(into);
            float side = f.pos.x < r.center.x ? -1f : 1f;
            at = new Vector2(r.center.x + side * r.width * .42f, r.center.y);
        }
        EndUltimate(f);
        if (pursuerA == f || pursuerB == f) EndPursuit();
        if (f.trail != null) ReleaseTrail(f);
        ReleaseStars(f);
        for (int i = 0; i < pool.Length; i++)
            if (pool[i].active && pool[i].partner == f && pool[i].state == State.Formation) BreakFormation(pool[i]);
        f.partner = null;
        f.state = State.Plunge;
        f.stateT = 0f;
        f.trick = Trick.None;
        f.stricken = stricken;
        f.plungeInto = into;
        f.plungeAt = at;
        f.spinVel = (Random.value < .5f ? -1f : 1f) * (stricken ? 420f : 90f);
        f.speed = Mathf.Max(f.speed, f.baseSpeed);
        f.alpha = 1f;
        f.grow = 1f;
        f.stretchX = f.stretchY = 1f;
        ApplyLook(f);
        plunger = f;
        Plunges++;
        return true;
    }

    bool ButtonLive(int i)
    {
        var b = buttons[i];
        if (b.rt == null || b.button == null || !b.button.isActiveAndEnabled) return false;
        Rect r = ButtonRect(i);
        return r.width > .1f && r.height > .05f && Overlaps(safe, r.center, 0f);
    }

    // The PAUSE lettering inside the logo sprite's bounds (the bounds carry
    // a wide glow margin).
    public Rect LogoLetters
    {
        get
        {
            return new Rect(logo.center.x - logo.width * .34f, logo.center.y - logo.height * .14f, logo.width * .68f, logo.height * .28f);
        }
    }

    // Where a button's word is drawn: the label's preferred size inside its
    // box, placed by its alignment (rows are as wide as the menu).
    public Rect LabelRect(int i)
    {
        Rect box = ButtonRect(i);
        var text = buttons[i].text;
        var lrt = text != null ? text.rectTransform : null;
        if (lrt == null || lrt.rect.width <= 0f || lrt.rect.height <= 0f) return box;
        Rect lbox = WorldRectOf(lrt);
        float w = Mathf.Min(1f, text.preferredWidth / lrt.rect.width) * lbox.width;
        float h = Mathf.Min(1f, text.preferredHeight / lrt.rect.height) * lbox.height;
        float x;
        switch (text.alignment)
        {
            case TextAnchor.UpperLeft: case TextAnchor.MiddleLeft: case TextAnchor.LowerLeft: x = lbox.xMin + w * .5f; break;
            case TextAnchor.UpperRight: case TextAnchor.MiddleRight: case TextAnchor.LowerRight: x = lbox.xMax - w * .5f; break;
            default: x = lbox.center.x; break;
        }
        float y;
        switch (text.alignment)
        {
            case TextAnchor.UpperLeft: case TextAnchor.UpperCenter: case TextAnchor.UpperRight: y = lbox.yMax - h * .5f; break;
            case TextAnchor.LowerLeft: case TextAnchor.LowerCenter: case TextAnchor.LowerRight: y = lbox.yMin + h * .5f; break;
            default: y = lbox.center.y; break;
        }
        return new Rect(x - w * .5f, y - h * .5f, w, h);
    }

    public Rect ButtonRect(int i)
    {
        return buttons[i].rt != null ? WorldRectOf(buttons[i].rt) : Rect.zero;
    }

    Rect WorldRectOf(RectTransform rt)
    {
        rt.GetWorldCorners(corners);
        Vector2 a = corners[0], b = corners[2];
        if (buttonCanvas == null || buttonCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            // an overlay canvas's corners are screen pixels
            int w = screenW > 0 ? screenW : ScreenInfo.Width, h = screenH > 0 ? screenH : ScreenInfo.Height;
            if (w <= 0 || h <= 0) return Rect.zero;
            a = ScreenToWorld(corners[0], w, h);
            b = ScreenToWorld(corners[2], w, h);
        }
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    Vector2 ScreenToWorld(Vector3 p, int w, int h)
    {
        return new Vector2(view.x + view.width * p.x / w, view.y + view.height * p.y / h);
    }

    void FlyPlunge(Flyer f, float dt)
    {
        // out of control: the spin winds up, it dives harder and harder
        float want = Mathf.Atan2(f.plungeAt.y - f.pos.y, f.plungeAt.x - f.pos.x);
        float diff = Mathf.DeltaAngle(f.heading * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        float rate = 2.5f + 3f * f.stateT;
        float prev = f.heading;
        f.heading += Mathf.Clamp(diff * 4f, -rate, rate) * dt;
        f.turn = (f.heading - prev) / dt;
        float top = 3.3f * Mathf.Sqrt(f.scale);
        f.speed = Mathf.MoveTowards(f.speed, top, 3.2f * dt);
        f.pos += Dir(f.heading) * f.speed * dt;
        f.spinVel = Mathf.MoveTowards(f.spinVel, Mathf.Sign(f.spinVel) * (f.stricken ? 900f : 620f), 500f * dt);
        f.spin += f.spinVel * dt;
        f.flame = f.stricken ? .2f : DockLaunch.Flare(Mathf.Clamp01(f.stateT));
        f.emit -= dt;
        if (f.emit <= 0f)
        {
            f.emit = .045f;
            Emit(ShipDamageFx.RowSmoke, f.pos, Random.insideUnitCircle * .2f, Random.Range(.35f, .5f), .1f * f.scale,
                 .22f * f.scale, 0f, Random.Range(-60f, 60f), .8f, new Color(.52f, .48f, .58f, .8f), PlungeSortBase + 1, f.layer);
        }

        bool there;
        if (f.plungeInto < 0)
        {
            // well into the letters, not grazing their edge
            Rect l = LogoLetters;
            var core = new Rect(l.center.x - l.width * .35f, l.center.y - l.height * .2f, l.width * .7f, l.height * .4f);
            there = Overlaps(core, f.pos, 0f) || (f.pos - f.plungeAt).sqrMagnitude < .1f * .1f;
        }
        else
        {
            Rect r = LabelRect(f.plungeInto);
            there = Overlaps(r, f.pos, f.radius * .3f) || (f.pos - f.plungeAt).sqrMagnitude < .1f * .1f;
        }
        if (there) { PlungeImpact(f); return; }
        if (f.stateT > 3.5f || !Overlaps(view, f.pos, .5f))
        {
            // missed somehow: it goes down into the wall instead
            plunger = null;
            f.state = State.Cruise;
            if (!Wreck(f, Dir(f.heading))) { Explode(f, .9f); Pops++; }
            Retire(f);
        }
    }

    void PlungeImpact(Flyer f)
    {
        plunger = null;
        Vector2 at = f.pos;
        int ship = f.id;
        Color energy = WeaponStyleTable.For(ship).energy;
        float s = f.scale;
        LastImpactPoint = at;
        if (f.plungeInto < 0)
        {
            LogoCrashes++; LastLogoImpactAt = now;
            // the logo flinches: kicked along the dive, tipped by the side it was hit
            ShakeLogo(Dir(f.heading), at.x < logo.center.x ? -1f : 1f);
        }
        else { ButtonCrashes++; LastButtonImpactAt = now; LastButtonHit = f.plungeInto; Wobble(f.plungeInto); }

        // a short flash and ring on top of it, sparks spraying back
        PlayFx(FlipbookFx.Mode.Flash, at, 1.25f * s, ship, energy, LogoFxSort + 1);
        PlayFx(FlipbookFx.Mode.Ring, at, 1.6f * s, ship, energy, LogoFxSort);
        PlayFx(FlipbookFx.Mode.WeaponImpact, at, .9f * s, ship, Color.white, LogoFxSort + 2);
        Vector2 back = -Dir(f.heading);
        for (int i = 0; i < 14; i++)
        {
            Vector2 d = (back + Random.insideUnitCircle * 1.1f).normalized;
            Emit(ShipDamageFx.RowSpark, at, d * Random.Range(2.2f, 4f), Random.Range(.18f, .32f), .1f * s, .04f, -8f, 0f, 1.2f,
                 Color.white, LogoFxSort + 2, Depth.Front);
        }

        // the hull bounces off in pieces and falls away, quickly
        var set = FragsFor(f);
        if (set != null)
        {
            f.fragsBusyUntil = now + 1f;
            Vector3 scale = new Vector3(Mathf.Abs(f.tr.localScale.x), Mathf.Abs(f.tr.localScale.y), 1f);
            int k = 0;
            for (int i = 0; i < PiecePool && k < set.count; i++)
            {
                var p = pieces[i];
                if (p.on) continue;
                Vector3 start = f.tr.TransformPoint(set.local[k].x, set.local[k].y, 0f);
                Vector2 out2 = (Vector2)start - at;
                out2 = out2.sqrMagnitude > 1e-6f ? out2.normalized : Random.insideUnitCircle.normalized;
                p.on = true; p.fall = true; p.landed = false; p.main = false;
                p.layer = f.layer; p.ship = ship; p.t = 0f;
                p.life = Random.Range(.42f, .52f);
                p.vel = (out2 * 1.2f + back * 1.6f) * Random.Range(1.6f, 2.6f) + new Vector2(0f, 1.6f);
                p.gravity = -11f;
                p.spin = (Random.value < .5f ? -1f : 1f) * Random.Range(500f, 1000f);
                p.angle = f.tr.eulerAngles.z;
                p.baseScale = scale;
                p.sr.sprite = set.sprites[k];
                p.sr.color = Color.white;
                p.sr.sortingOrder = LogoFxSort + 1;
                if (spriteMaterial != null) p.sr.sharedMaterial = spriteMaterial;
                p.sr.enabled = p.sr.sprite != null;
                var tr = p.sr.transform;
                tr.position = start;
                tr.rotation = Quaternion.Euler(0f, 0f, p.angle);
                tr.localScale = scale;
                k++;
            }
        }
        f.state = State.Cruise;
        Retire(f);
        nextSpawnAt[(int)f.layer] = Mathf.Max(nextSpawnAt[(int)f.layer], now + respawnDelay.x);
    }

    // ------------------------------------------------------- button wobble

    // Held cel poses on the label (x, y, ticks); the last is exactly its own scale.
    static readonly Vector3[] WobblePoses =
    {
        new Vector3(1.1f, .88f, 2), new Vector3(.95f, 1.06f, 2), new Vector3(1.03f, .98f, 2), new Vector3(1f, 1f, 0),
    };

    void Wobble(int i)
    {
        if (i < 0 || i >= buttons.Length || buttons[i].label == null) return;
        if (!buttons[i].wobbling) buttons[i].labelScale = buttons[i].label.localScale;
        buttons[i].wobbling = true;
        buttons[i].wobbleT = 0f;
    }

    void TickWobbles(float dt)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            if (!buttons[i].wobbling) continue;
            var label = buttons[i].label;
            if (label == null) { buttons[i].wobbling = false; continue; }
            buttons[i].wobbleT += dt;
            float ticks = buttons[i].wobbleT * 24f;
            int pose = 0;
            float acc = 0f;
            while (pose < WobblePoses.Length - 1 && ticks >= acc + WobblePoses[pose].z) { acc += WobblePoses[pose].z; pose++; }
            var b = buttons[i].labelScale;
            if (pose >= WobblePoses.Length - 1)
            {
                label.localScale = b;   // exactly as it was
                buttons[i].wobbling = false;
                continue;
            }
            var p = WobblePoses[pose];
            label.localScale = new Vector3(b.x * p.x, b.y * p.y, b.z);
        }
    }

    void RestoreButtons()
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            if (!buttons[i].wobbling) continue;
            if (buttons[i].label != null) buttons[i].label.localScale = buttons[i].labelScale;
            buttons[i].wobbling = false;
        }
    }
}
