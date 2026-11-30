using UnityEngine;

// Frost elites (see FrostElites.cs for the shared rules and FrostFlight): Whiteout Sentinel (patrol, padring): its brain, the armour shatter and the icicle barrage built on it.

// Whiteout Sentinel: a slow ironclad PATROLLING the top. Flies straight legs from one side of the board to the other along the top
// (topMargin under it, never above the player's reach), a rest at each end, at a steady slow pace, never dodging anything
// (Steadfast), its prow (and its plates) turned on the pilot. It does not come down to the pilot or toward its lane. It fires at the
// ENDS of its legs (WantsAttack: resting at one, or within EndHold of it) -- the anchor planted at the rail.
public class PatrolBrain : EliteBrain
{
    public const float Pace = .6f, Rest = 1.2f, EndMargin = .5f, EndHold = .9f;
    float side = 1f, rest;
    public float Side => side;
    public int Legs { get; private set; }
    public float Height => ship.ZoneY(ship.ReachY(EliteSystem.ViewTop - def.topMargin));
    public float EndX => side * FrostFlight.Edge(def, EndMargin);

    public PatrolBrain() { Id = "patrol"; }

    protected override void OnBind() { side = ship.Script.Alternate("side", -1f); }
    public override void OnJoin() { rest = 0f; side = Pos.x >= 0f ? -1f : 1f; }
    public override Vector2 JoinFrom => Vector2.up;

    public override Vector2 Goal(Vector2 seen, float dt)
    {
        Clock += dt;
        if (rest > 0f) { rest -= dt; return new Vector2(Pos.x, Height); }
        float endX = EndX;
        if (Mathf.Abs(Pos.x - endX) < .15f) { side = -side; Legs++; rest = Rest; return new Vector2(Pos.x, Height); }
        return new Vector2(endX, Height);
    }

    public override bool Steadfast => true;
    public override float SpeedScale => Pace;
    public override float MinAttackAbove => 1.5f;
    public override bool WantsAttack(Vector2 seen) =>
        Pos.y > seen.y + MinAttackAbove && (rest > 0f || Mathf.Abs(Pos.x) > FrostFlight.Edge(def, EndMargin) - EndHold);
    public override float? FaceDeg(Vector2 seen) => FaceTowards(seen);
}

// Whiteout Sentinel's plates: armour shatter. hazardCount ice plates (rims drawn on its prow, outermost first) soak every hit but a
// pause jump, a shielded ram or a rail: each costs a plate instead of a heart (then PlateGrace of no more plate losses). The broken
// plate's ice comes back at you: two cone edges blink from its eye for SprayDelay, then shotCount shards fan out along them
// (shotSpread apart). Its own attack while plated: a shard from each side emitter at the pilot. Stripped (the damaged drawing) the
// armour has nothing left to soak with: IcicleBarrageAttack takes over (this one then just keeps shooting). There is no charge.
public class ArmourShatterAttack : EliteAttack
{
    public const float SprayDelay = .4f, PlateGrace = .3f, ConeLength = 2.4f;
    int plates;
    float plateGrace, sprayIn = -1f, clock;
    SpriteRenderer[] plateArt;
    SpriteRenderer coneL, coneR;
    public int Plates => plates;
    // Every plate gone at once (tests: the hearts underneath).
    public void Strip()
    {
        plates = 0;
        if (plateArt != null) foreach (var p in plateArt) p.enabled = false;
    }
    public bool Stripped => plates <= 0;
    public int Shattered { get; private set; }
    public int Sprays { get; private set; }
    public bool SprayTelegraphed => sprayIn >= 0f;
    public bool PlateShown(int i) => plateArt != null && i < plateArt.Length && plateArt[i].enabled;

    public ArmourShatterAttack() { Id = "armour_shatter"; }

    protected override void OnBind() { plates = Mathf.Max(1, def.hazardCount); }

    public override bool Aimed => true;
    public override bool ShowsDamaged => Stripped;

    public float ConeHalf => Mathf.Max(8f, def.shotSpread * (Mathf.Max(2, def.shotCount) - 1) * .5f);

    public override bool FriendlyInLine(Vector2 seen)
    {
        Vector2 to = seen - ship.Position;
        float dist = to.magnitude;
        return dist > 1e-3f && EliteOnLine(ship.Position, to / dist, dist + .5f, .5f);
    }

    public override void BeginAction()
    {
        base.BeginAction();
        // plated: a shard from each side emitter at the pilot
        for (int m = 1; m < def.muzzles.Length; m++)
            Fire(m, Deg(ship.AimSeen - ship.MuzzleWorld(m)), def.shotSpeed);
    }

    public override bool StepAction(float dt)
    {
        t += dt;
        return t >= def.actionSeconds * .5f;
    }

    public override bool Absorbs(EliteDamage cause, Vector3 at)
    {
        if (plates <= 0 || cause == EliteDamage.Teleport || cause == EliteDamage.ShieldRam || cause == EliteDamage.Domino || cause == EliteDamage.Rail) return false;
        if (plateGrace > 0f) return true;
        plates--;
        Shattered++;
        plateGrace = PlateGrace;
        if (sprayIn < 0f) sprayIn = SprayDelay;
        if (plateArt != null && plates < plateArt.Length)
        {
            plateArt[plates].enabled = false;
            EliteSystem.Fx.Sparks(plateArt[plates].transform.position, def.ShotCore, 10);
        }
        // stripped: it answers soon (the barrage)
        if (plates == 0 && ship.State == EliteState.Follow) ship.AttackCooldown = Mathf.Min(ship.AttackCooldown, .5f);
        return true;
    }

    public override void Passive(float dt)
    {
        clock += dt;
        if (plateArt == null) Build();
        if (plateGrace > 0f) plateGrace -= dt;
        for (int i = 0; i < plateArt.Length; i++)
        {
            if (!plateArt[i].enabled) continue;
            Color c = plateArt[i].sprite == EliteFxArt.Plate ? def.ShotCore : Color.white;   // (the painted plates carry their own ice colours)
            c.a = (i == plates - 1 && plateGrace > 0f) ? 1f : Mathf.FloorToInt((clock + i * .2f) / (8f * EliteArt.Tick)) % 2 == 0 ? .8f : .6f;
            plateArt[i].color = c;
        }
        if (sprayIn < 0f) return;
        sprayIn -= dt;
        Vector2 eye = ship.MuzzleWorld(0);
        float face = ship.MuzzleDeg(0);
        if (sprayIn >= 0f)
        {
            // the telegraph: the cone's two edges blink from its eye
            bool on = Mathf.FloorToInt(sprayIn / (2f * EliteArt.Tick)) % 2 == 0;
            Edge(coneL, eye, face + ConeHalf, on);
            Edge(coneR, eye, face - ConeHalf, on);
            return;
        }
        coneL.enabled = coneR.enabled = false;
        sprayIn = -1f;
        Sprays++;
        int n = Mathf.Max(2, def.shotCount);
        for (int i = 0; i < n; i++)
            Fire(0, face + (i - (n - 1) * .5f) * def.shotSpread, def.shotSpeed);
    }

    void Edge(SpriteRenderer sr, Vector2 from, float deg, bool on)
    {
        sr.enabled = true;
        BeamKeyline.SquareSight(sr, from, deg, ConeLength, TelegraphStyle.LineWidth, def.ShotColor, on ? TelegraphStyle.LineAlpha : TelegraphStyle.LineAlphaLow);
    }

    void Build()
    {
        int n = Mathf.Max(1, def.hazardCount);
        plateArt = new SpriteRenderer[n];
        // rims ahead of its prow, innermost (index 0, the last to go) to outermost
        Vector2 tip = def.muzzles.Length > 0 ? def.PixelToLocal(def.muzzles[0].x, def.muzzles[0].y - 36f) : Vector2.up * .3f;
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("Plate" + i);
            go.transform.SetParent(ship.HullTransform, false);
            // (the painted glacier plates, frost_attack_plate.png, when shipped: each outer plate a hair behind the one inside it)
            var rim = AttackArt.PlateRim(1, i);
            go.transform.localPosition = (Vector3)(tip + Vector2.up * (.035f + i * .07f)) + Vector3.forward * (rim != null ? .001f * i : 0f);
            go.transform.localScale = Vector3.one * def.cellWorldSize * (.42f + i * .1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = rim != null ? rim : EliteFxArt.Plate;
            sr.sortingOrder = EliteShip.PlayOrder + 1;
            sr.enabled = i < plates;
            plateArt[i] = sr;
        }
        coneL = Line("ConeL");
        coneR = Line("ConeR");
    }

    SpriteRenderer Line(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(ship.transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = EliteFxArt.Sight;
        sr.sortingOrder = EliteShip.PlayOrder - 1;
        sr.enabled = false;
        return sr;
    }

    public override void OnDeath()
    {
        sprayIn = -1f;
        if (coneL != null) coneL.enabled = coneR.enabled = false;
    }
}

// Whiteout Sentinel: the barrage. While it has plates it is armour_shatter (plates soak hits and spray shards). Once STRIPPED it stops
// soaking and calls down ICICLES: the long tell (BarrageTell x tellSeconds, planted) marks the lanes with ice glyphs -- three down each
// lane -- from its first frame, locked: Lanes marked lanes (BaseLanes, one more at two hearts lost, one more at four) among Lanes + 1
// columns evenly spread between the rails; the one column left bare is the SAFE LANE, always the column beside the pilot's toward the
// middle. Then the icicles come down their lanes one after another from the top (a sweep from one end, SeqGap apart, quicker and
// faster-falling for every heart lost), the lane's glyphs going out as its icicle drops. No charge: it never moves at the pilot.
public class IcicleBarrageAttack : ArmourShatterAttack
{
    public const int BaseLanes = 4, MaxLanes = 6, Glyphs = 3;
    public const float BarrageTell = 1.7f, SeqGap = .42f, SeqGapStep = .05f, SeqGapMin = .18f, FallSpeed = 5.4f, FallStep = .35f, GlyphWidth = .22f, SkyAbove = .4f;
    readonly bool[] marked = new bool[MaxLanes + 1];
    readonly int[] order = new int[MaxLanes];
    EliteMarks glyphs;
    int columns, safe, lanes, dropped;
    float next;
    bool planned;
    // the painted barrage (FrostIcicleArt, user-approved "crystal spears"): the lane glyph, the icicle forming at the top of the next
    // lane, the falling spear and its shatter. Without the file: the procedural glyph and the generic shell, as before.
    bool art;
    SpriteRenderer forming;

    public IcicleBarrageAttack() { Id = "icicle_barrage"; }
    protected override void OnBind()
    {
        base.OnBind();
        art = FrostIcicleArt.Has && FrostIcicleArt.Glyph != null && FrostIcicleArt.Spear != null;
        glyphs = new EliteMarks(ship, (MaxLanes + 1) * Glyphs, art ? FrostIcicleArt.Glyph : EliteFxArt.Icicle, art);
        if (art)
        {
            // (an attack mark like the lane glyphs: under a "Marks" node, drawn over the rails -- EliteFightZoneTest's hull-under-rails rule skips marks)
            var marks = new GameObject("Marks").transform;
            marks.SetParent(ship.transform, false);
            var go = new GameObject("IcicleForming");
            go.transform.SetParent(marks, false);
            forming = go.AddComponent<SpriteRenderer>();
            forming.sortingOrder = EliteMarks.Order + 1;
            forming.enabled = false;
        }
    }

    public bool Painted => art;
    public bool FormingShown => forming != null && forming.enabled;

    // The icicle growing at the top of `column`, `left` seconds before it drops (hidden outside the last FormSeconds).
    void ShowForming(int column, float left)
    {
        if (forming == null) return;
        if (column < 0 || left > FrostIcicleArt.FormSeconds || left < 0f) { forming.enabled = false; return; }
        int n = FrostIcicleArt.FormCount;
        int k = Mathf.Clamp(Mathf.FloorToInt((1f - left / FrostIcicleArt.FormSeconds) * n), 0, n - 1);
        var sp = FrostIcicleArt.Form(k);
        if (sp == null) { forming.enabled = false; return; }
        // drawn to the falling spear's scale, hanging from the top of the view
        var spear = FrostIcicleArt.Spear;
        float sc = FrostIcicleArt.SpearLength / Mathf.Max(.01f, spear != null ? spear.bounds.size.y : 1f);
        forming.sprite = sp;
        forming.transform.localScale = Vector3.one * sc;
        forming.transform.rotation = Quaternion.identity;
        forming.transform.position = new Vector3(ColumnX(column), EliteSystem.ViewTop - sp.bounds.size.y * sc * .5f, 0f);
        forming.enabled = true;
    }

    void HideForming() { if (forming != null) forming.enabled = false; }

    public override bool HoldsDuringTell => Stripped;
    public override float TellSeconds => Stripped ? BaseTell * BarrageTell : base.TellSeconds;
    public int HeartsLost => Mathf.Max(0, def.hearts - ship.ScriptHearts);
    // (a scripted barrage beat names its lanes in shotCount; otherwise the lanes grow with the hearts lost)
    public int LaneCount => ship.Script.Varied ? Mathf.Clamp(def.shotCount, 3, MaxLanes) : Mathf.Min(MaxLanes, BaseLanes + (HeartsLost >= 2 ? 1 : 0) + (HeartsLost >= 4 ? 1 : 0));
    public int Columns => columns;
    public int Safe => safe;
    public int Lanes => lanes;
    public int Dropped => dropped;
    public bool Planned => planned;
    public float Gap => ship.Script.Varied ? Mathf.Max(SeqGapMin, def.shotInterval) : Mathf.Max(SeqGapMin, SeqGap - SeqGapStep * HeartsLost);
    public float Fall => ship.Script.Varied ? Mathf.Max(1f, def.shotSpeed) : FallSpeed + FallStep * HeartsLost;
    public bool Marked(int column) => column >= 0 && column < columns && marked[column];
    public EliteMarks Glyph => glyphs;
    public int Barrages { get; private set; }

    // The centre of column i (columns evenly spread between the rails).
    public float ColumnX(int i)
    {
        float edge = EliteSystem.RailEdge;
        return -edge + (i + .5f) * 2f * edge / Mathf.Max(1, columns);
    }

    public float ColumnWidth => 2f * EliteSystem.RailEdge / Mathf.Max(1, columns);

    void Plan(Vector2 seen)
    {
        lanes = LaneCount;
        columns = lanes + 1;
        int mine = 0;
        float best = float.MaxValue;
        for (int i = 0; i < columns; i++) { float d = Mathf.Abs(ColumnX(i) - seen.x); if (d < best) { best = d; mine = i; } }
        // the safe lane: beside the pilot's column, toward the middle
        safe = mine + (seen.x > 0f ? -1 : 1);
        if (safe < 0 || safe >= columns) safe = mine + (safe < 0 ? 1 : -1);
        safe = Mathf.Clamp(safe, 0, columns - 1);
        for (int i = 0; i < columns; i++) marked[i] = i != safe;
        // the sweep: from one end to the other
        bool fromLeft = ship.Script.Alternate("sweep") > 0f;
        int n = 0;
        for (int k = 0; k < columns; k++)
        {
            int c = fromLeft ? k : columns - 1 - k;
            if (c != safe) order[n++] = c;
        }
        dropped = 0;
        planned = true;
    }

    void ShowGlyphs(bool fast)
    {
        float top = Mathf.Min(EliteSystem.ViewTop - .6f, ship.ZoneTop), low = EliteSystem.ViewBottom + 1.1f;
        for (int c = 0; c < columns; c++)
        {
            for (int g = 0; g < Glyphs; g++)
            {
                int slot = c * Glyphs + g;
                if (!marked[c] || LaneDone(c)) { glyphs.Hide(slot); continue; }
                float y = Mathf.Lerp(top, low, g / (Glyphs - 1f));
                glyphs.Set(slot, new Vector2(ColumnX(c), y), art ? FrostIcicleArt.GlyphWidth * .5f : GlyphWidth, def.ShotColor, fast);
            }
        }
    }

    bool LaneDone(int column)
    {
        for (int k = 0; k < dropped; k++) if (order[k] == column) return true;
        return false;
    }

    public override void BeginTell(Vector2 seen)
    {
        base.BeginTell(seen);
        planned = false;
        glyphs.HideAll();
        if (!Stripped) return;
        Plan(seen);
        ShowGlyphs(false);
    }

    public override void StepTell(float dt)
    {
        t += dt;
        if (Stripped && planned)
        {
            ShowGlyphs(t > TellSeconds * Mathf.Min(.6f, def.aimCommit));
            if (art && lanes > 0) ShowForming(order[0], TellSeconds - t);
        }
    }

    public override void Cancel()
    {
        glyphs.HideAll();
        HideForming();
        planned = false;
    }

    public override void BeginAction()
    {
        if (!Stripped || !planned) { base.BeginAction(); return; }
        t = 0f;
        next = 0f;
        dropped = 0;
        Barrages++;
        ship.OnFired(0, ship.MuzzleDeg(0));
    }

    public override bool StepAction(float dt)
    {
        if (!Stripped || !planned) return base.StepAction(dt);
        t += dt;
        while (dropped < lanes && t >= next)
        {
            int c = order[dropped];
            // out of the sky over its lane
            var ic = FireFrom(new Vector2(ColumnX(c), EliteSystem.ViewTop + SkyAbove), -90f, Fall, EliteShots.Kind.Shell);
            if (ic != null) EliteSystem.Fx.Sparks(new Vector2(ColumnX(c), EliteSystem.ViewTop - .1f), def.ShotCore, 4);
            // the painted spear and its shatter (drawing only: kind, hit radius and speed are the shell's)
            if (ic != null && art) ic.Reskin(FrostIcicleArt.SpearSkin(def.shotSize), FrostIcicleArt.Break, FrostIcicleArt.BreakSize, FrostIcicleArt.BreakFps);
            dropped++;
            next += Gap;
            ShowGlyphs(true);
        }
        if (dropped < lanes) ShowGlyphs(true);
        if (art) { if (dropped < lanes) ShowForming(order[dropped], next - t); else HideForming(); }
        return dropped >= lanes && t >= def.actionSeconds;
    }

    public override void End()
    {
        glyphs.HideAll();
        HideForming();
        planned = false;
    }

    public override void Passive(float dt)
    {
        base.Passive(dt);
        glyphs.Step(dt);
    }

    public override void OnDeath()
    {
        base.OnDeath();
        glyphs.HideAll();
        planned = false;
    }
}
