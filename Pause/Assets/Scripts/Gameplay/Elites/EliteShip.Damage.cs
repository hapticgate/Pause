using System.Collections.Generic;
using UnityEngine;

// EliteShip, continued from EliteShip.cs (damage, lost hearts, the pilot's hooks, blink, muzzles).

public partial class EliteShip
{
    // ---- damage -------------------------------------------------------------

    // `amount` hearts; false if refused (its window, a soaking shield / plate).
    // Weapon hits have no cooldown; Teleport (its own BlinkGuardSeconds), ShieldRam and
    // Domino ignore every window; the rest (contact, crashes, rails, friendly fire, combo links) respect GraceSeconds.
    public bool TakeHit(EliteDamage cause, Vector3 at, int amount = 1) => TakeHeartDamage(cause, at, Mathf.Max(1, amount));

    // Coin damage arrives as actual quarter-heart amounts, with no second drone multiplier or hidden bank.
    public bool TakeHeartDamage(EliteDamage cause, Vector3 at, float amount)
    {
        string by = HitBy;
        HitBy = null;
        if (State == EliteState.Dead || !InPlay || amount <= 0f) return false;
        if (GravityRun.Pulling) return false;   // (THE PULL: no elite takes damage while the ship is pulled down -- it flees)
        if (EscapeBoosting) return false;   // (boosting away after the spool-up: out of reach, EliteShip.Exit.cs)
        // Weapon hits can land continuously. Physical collisions retain their existing contact guard.
        if (cause != EliteDamage.PlayerWeapon && grace > 0f && cause != EliteDamage.ShieldRam && cause != EliteDamage.Domino && cause != EliteDamage.Teleport) return false;
        // (a shield link or an armour plate soaks it: no heart)
        // (down low in the gravity run the guns go through: GravityRunTuning.GunsPierceShields)
        bool pierce = GravityRunTuning.GunsPierceShields && RushHeld && cause == EliteDamage.PlayerWeapon;
        if (Attack != null && !pierce && Attack.Absorbs(cause, at)) return false;
        int before = Hearts;
        int units = UnitsFor(amount);
        if (Shell.Any)
        {
            int broken;
            units = Shell.Absorb(units, out broken);   // the outer bar first; overflow carries inward
            LayersBroken += broken;
        }
        heartQuarters = Mathf.Max(0, heartQuarters - units);
        LastHitCause = cause;
        LastHitBy = by;
        impactPending = true;
        impactAt = at;
        grace = GraceSeconds;
        hitBlock = HitBlockSeconds;
        hitFlash = HitFlashSeconds;
        Vector2 away = (Vector2)transform.position - (Vector2)at;
        if (away.sqrMagnitude > 1e-6f) velocity += away.normalized * 1.5f;
        if (heartsView != null) heartsView.Refresh();
        if (Bar != null) Bar.Refresh();   // (health bar: drawn on a hit only)
        EliteSystem.Fx.Sparks(at, Def.HeartColor, 6);
        if (Hearts <= 0) Die(cause);
        else if (Hearts < before) HeartLost(at);
        return true;
    }

    // ---- a lost heart: flinch, maybe a new phase, maybe the one scripted exit ------------------------------

    // The hit is SEEN: a knock-back away from the impact and a shudder (no invulnerable disappearance). A wind-up in progress is
    // broken off. When the hearts take it into a new phase (Script.OnHearts) the loop restarts after a breath with a harder kick
    // and a ring of sparks. At its last heart a hurtHide elite may make ONE scripted exit-and-return (Script.LastExit).
    void HeartLost(Vector3 at)
    {
        Vector2 pos = transform.position;
        Vector2 away = pos - (Vector2)at;
        away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector2.up;
        flinch = FlinchSeconds;
        if (State == EliteState.Attack && attackPhase == 0) BreakOff();
        // (an action in progress finishes under the old phase's numbers: EndAttack takes the new phase)
        bool phased = State != EliteState.Attack && ApplyPhase();
        velocity += away * (phased ? PhaseKick : FlinchKick);
        if (phased) cooldown = Mathf.Max(Script.WaitSeconds(), EliteTuning.Gap(EliteScriptRunner.PhaseBreath));
        if (ScriptHearts == 1 && Def.hurtHide && !Def.armored && !lastExitDone && State != EliteState.Retreat && !RushHeld)   // (never in the gravity run: it holds the board)
        {
            lastExitDone = true;
            string how = Script.LastExit;
            if (how == "none") return;
            int side = how == "left" ? 0 : how == "right" ? 1 : how == "top" ? 2 : -1;
            BeginHide(side);
        }
    }

    // The hearts took it into a new phase of the script: the loop restarts at its first step, with the new phase's numbers.
    bool ApplyPhase()
    {
        if (!Script.OnHearts(ScriptHearts)) return false;
        EliteSystem.Fx.Sparks(transform.position, Def.ShotColor, 12);
        Script.Begin();
        Brain.OnPhase(Script.Phase);
        return true;
    }

    void StepExitWarning()
    {
        bool want = State != EliteState.Retreat && State != EliteState.Dead && engageLeft > 0f && engageLeft <= Script.ExitTell;
        if (want && !exitWarn) EliteSystem.Fx.Sparks(transform.position, Def.EngineColor, 10);
        exitWarn = want;
        if (!want && warnTinted) { warnTinted = false; hull.color = Color.white; }
    }

    public bool TakeImpact(out Vector3 at)
    {
        at = impactAt;
        bool had = impactPending;
        impactPending = false;
        return had;
    }

    // A board clear that must not leave it standing (the boss's landing
    // shockwave, FriendlyFire.ShockwaveHit): it dies now by `cause` -- its
    // grace and armour aside -- through the ordinary death (reward, cue).
    public void ForceDie(EliteDamage cause)
    {
        if (State == EliteState.Dead) { HitBy = null; return; }
        LastHitCause = cause;
        LastHitBy = HitBy;
        HitBy = null;
        Hearts = 0;
        if (heartsView != null) heartsView.Refresh();
        Die(cause);
    }

    // A boss starts: an elite on the board boosts away (-BossArrivalEscapePenalty score); one lifting off is destroyed through the normal
    // death (explosion, debris), paying nothing and costing nothing; a parked or hidden one is simply removed.
    public void DismissForBoss()
    {
        if (State == EliteState.Dead) return;
        // An elite still on the board when a boss arrives is not destroyed: it boosts away (the normal escape) and the pilot loses a
        // flat BossArrivalEscapePenalty (floored at 0). One already retreating just carries on with the normal escape.
        if (Dogfight) { LeaveQuietly(); return; }   // (the low pass's elites break off for the boss: no penalty)
        if (InPlay)
        {
            if (State != EliteState.Retreat) { bossEscape = true; BeginRetreat(); }
            return;
        }
        bool show = InPlay || State == EliteState.LiftOff;
        Hearts = 0;
        if (heartsView != null) heartsView.Refresh();
        State = EliteState.Dead;
        Dismissed++;
        Live.Remove(this);
        col.enabled = false;
        if (target != null) ClearTarget.Release(gameObject);
        if (footprint != null) footprint.enabled = false;
        if (Attack != null) { Attack.OnDeath(); Attack.End(); }
        sight.enabled = false;
        if (show) EliteDeath.Play(this, EliteDamage.Domino);
        BossUtil.Kill(gameObject);
    }
    public static int Dismissed;
    public const int BossArrivalEscapePenalty = ScoreRules.EliteEscapePenalty;   // score lost when an elite boosts away because a boss arrived
    bool bossEscape;

    void Die(EliteDamage cause)
    {
        State = EliteState.Dead;
        if (Bar != null) Bar.Refresh();   // (dead: the health bar goes back to the pool now, not after the death animation)
        Kills++;
        LastKillCause = cause;
        if (cause == EliteDamage.Crash || cause == EliteDamage.Rail || cause == EliteDamage.FriendlyFire) CrashKills++;
        Live.Remove(this);
        col.enabled = false;
        if (target != null) ClearTarget.Release(gameObject);
        if (footprint != null) footprint.enabled = false;
        if (Attack != null) { Attack.OnDeath(); Attack.End(); }
        EliteRewards.Pay(this);
        if (barMode) DamageNumbers.EliteOrBossKill(Mathf.Max(lastHitHp, 1f), transform.position);   // (the kill's number: only elites and bosses show one)
        if (Died != null) Died(this, cause, LastHitBy);
        EliteDeath.Play(this, cause);
        // Brought down by the pilot: it may set off a DEATH COMBO.
        if (cause == EliteDamage.PlayerWeapon || cause == EliteDamage.Teleport || cause == EliteDamage.ShieldRam)
            DeathCombo.OnPlayerKill(gameObject);
        BossUtil.Kill(gameObject);
    }

    // IShipAttackTarget: every player weapon, the ultimate's homing shots,
    // the red atom's free shot and the secret powers (ShipAttackHits).
    public void TakeShipAttack(int ship, float weight, Vector3 at)
    {
        if (!InPlay || weight <= 0f) return;
        Vector3 blast = Vector3.Lerp(transform.position, at, .5f);
        if (TakeHit(EliteDamage.PlayerWeapon, at))
            TargetExplosion.Spawn(blast, TargetExplosion.KindForWorld(Def != null ? Def.world : null), TargetExplosion.Size.Small, ship);
    }

    public void TakeDroneAttack(int ship, float damage, Vector3 at)
    {
        if (!InPlay || damage <= 0f) return;
        Vector3 blast = Vector3.Lerp(transform.position, at, .5f);
        if (Dogfight) damage *= GravityRun.EliteGunDamage;   // (THE GRAVITY RUN: the guns hit a held elite harder)
        DroneScoring.InProgress = true;   // (a kill by this shot pays as a drone kill: DroneScoring)
        bool landed;
        try { landed = TakeHeartDamage(EliteDamage.PlayerWeapon, at, damage); }
        finally { DroneScoring.InProgress = false; }
        if (landed)
            TargetExplosion.Spawn(blast, TargetExplosion.KindForWorld(Def != null ? Def.world : null), TargetExplosion.Size.Small, ship);
    }

    // ---- hooks for the pilot's side ----------------------------------------

    // TeleportFx.Strike: a pause jump landed on it. An elite is a mini-boss
    // (user, 2026-10-28): the pause does not erase it -- it costs exactly ONE
    // heart through TakeHit (its grace window does not refuse it; a shield link
    // or armour plate may still soak it) and, when it survives, a "PAUSE
    // BLOCKED" popup over it. Then BlinkGuardSeconds of blink immunity: a blink
    // landing again inside it (Strike and StrikeElites in one jump, a second
    // jump inside the same pause) costs nothing. At its last heart the jump is
    // an ordinary elite kill (ELITE DOWN). It resolves on the landing frame,
    // while the world is still frozen; a survivor is flung out of the landing
    // blast so the ship doesn't sit inside it. A jump onto an elite's shot
    // erases the shot. True when handled.
    public static bool TeleportStrike(GameObject go, Vector3 at)
    {
        if (go == null) return false;
        var elite = go.GetComponent<EliteShip>();
        if (elite != null)
        {
            if (!elite.InPlay) return true;
            if (elite.blinkGuard > 1e-4f) { BlinksGuarded++; return true; }
            // (the pause rules, enemy_hp_bars: a fixed share of its max HP per hit; else the old two hearts)
            bool hit = elite.barMode && PauseAttackTuning.Active
                ? elite.TakeHeartDamage(EliteDamage.Teleport, at, PauseAttackTuning.EliteHpDamage(elite.MaxHp) / EnemyHp.PerHeart)
                : elite.TakeHit(EliteDamage.Teleport, at, TeleportHearts);
            if (hit) elite.blinkGuard = BlinkGuardSeconds;
            if (elite != null && elite.State != EliteState.Dead)
            {
                if (hit) elite.ShowPauseBlocked();
                elite.Shove(at, TeleportFx.BlastRadius + elite.Def.hullRadius + .1f);
            }
            return true;
        }
        // (a rail mine's laser only where the hull lands on it: RailMineLaser.BlinkStrike)
        return EliteShots.EraseHitbox(go) || RailMineLaser.BlinkStrike(go, at) || AttackHazard.BlinkStrike(go, at);
    }

    // The "PAUSE BLOCKED" word over a survivor of a pause jump: the ELITE DOWN popup's size and hold, in the elite's world cue
    // colour (Space's own magenta; no pink elsewhere), no outline.
    void ShowPauseBlocked()
    {
        PauseBlocks++;
        ShowBlockedWord(PauseBlockedWord);
    }

    // "SHIELD BLOCKED": the same word, once per ShieldBlockedGap per elite, over a shield bash it survived.
    void ShowShieldBlocked()
    {
        if (shieldWordGap > 1e-4f) return;
        shieldWordGap = ShieldBlockedGap;
        ShieldBlocks++;
        ShowBlockedWord(ShieldBlockedWord);
    }

    void ShowBlockedWord(string word)
    {
        Color c = PauseBlockedColour(Def != null ? Def.WorldIndex : 0);
        Vector3 at = transform.position;
        if (PauseBlockedHook != null) PauseBlockedHook(word, at, c);
        if (!Application.isPlaying) return;
        var hud = ScoreHud.Current;
        if (hud != null) hud.ShowWord(word, at, c, ScoreHud.EliteWordSize, ScoreHud.EliteWordSeconds, ScoreHud.EliteWordRise);
    }

    public static Color PauseBlockedColour(int world)
    {
        return WorldCue.IsSpace(world) ? AkiraPalette.Magenta : WorldCue.Body(world);
    }

    // collisionDetection, shielded (blue atom / Cloak): an elite is rammed like a boss (BossRam). A ram that lands is
    // BossRam.RamWeight of a heart (banked in ramDamage; a whole heart goes through TakeHit, so the last one is an
    // ordinary kill: ELITE DOWN, chain reward, death combo) and costs the shield BossRam.RamShieldCost seconds. The
    // boss's hit window (BossConfig.HitInvulnerableSeconds) opens on it; a ram inside that window, or a heart
    // window (hitBlock), is shrugged off for free. An elite shot is absorbed. True when handled.
    public static bool ShieldRam(GameObject go, Vector3 shipAt, int ship = 0)
    {
        if (go == null) return false;
        var elite = go.GetComponent<EliteShip>();
        if (elite != null)
        {
            elite.Ram(shipAt, ship);
            return true;
        }
        // (a rail mine's laser is absorbed the same way: RailMineLaser)
        return EliteShots.EraseHitbox(go) || RailMineLaser.EraseHitbox(go) || AttackHazard.EraseHitbox(go);
    }

    public static int Rams;   // tests: landed shielded rams

    void Ram(Vector3 at, int ship)
    {
        if (!InPlay) return;
        if (ramBlock > 1e-4f || hitBlock > 1e-4f) { ShowShieldBlocked(); return; }
        ramBlock = BossRam.EliteRamBlockSeconds;
        Rams++;
        BossRam.SpendShield(BossRam.EliteRamShieldCost);   // (none: an elite has double hearts now, a ram costs it a heart but the shield no time)
        ramDamage += BossRam.RamWeight;
        if (ramDamage >= 1f - 1e-4f)
        {
            // (a soaking Frost link / plate refuses it: the heart stays owed for the next ram)
            if (TakeHit(EliteDamage.ShieldRam, at, 1)) ramDamage = Mathf.Max(0f, ramDamage - 1f);
            else ramDamage = 1f;
            if (State != EliteState.Dead) ShowShieldBlocked();   // (survived: a lost heart, or soaked by a link / plate)
            return;
        }
        hitFlash = HitFlashSeconds;
        ShowShieldBlocked();
        EliteSystem.Fx.Sparks(at, Def.HeartColor, 4);
        TargetExplosion.Spawn(Vector3.Lerp(transform.position, at, .5f), TargetExplosion.KindForWorld(Def != null ? Def.world : null), TargetExplosion.Size.Small, ship);
    }

    // collisionDetection, unshielded: the pilot pays a heart as for any
    // enemy; the elite loses one too and is knocked away instead of being
    // destroyed. True for an elite (don't Destroy it); an elite shot is
    // left to the normal path (its hitbox is destroyed, the shot recycles).
    public static bool Rammed(GameObject go, Vector3 shipAt)
    {
        if (go == null) return false;
        var elite = go.GetComponent<EliteShip>();
        if (elite == null) return false;
        elite.TakeHit(EliteDamage.PlayerContact, shipAt);
        if (elite != null && elite.State != EliteState.Dead) elite.Shove(shipAt, elite.Def.hullRadius + .75f);
        return true;
    }

    void Shove(Vector3 from, float distance)
    {
        Vector2 away = (Vector2)transform.position - (Vector2)from;
        away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector2.up;
        Vector2 p = (Vector2)from + away * distance;
        p = ClampGoal(p);
        transform.position = new Vector3(p.x, p.y, 0f);
        velocity = away * 3f;
        Physics2D.SyncTransforms();
    }

    // ---- blink (skirmisher) ---------------------------------------------------

    public Vector2 BlinkSpot()
    {
        Vector2 pos = transform.position;
        Vector2 toPilot = seen - pos;
        Vector2 side = toPilot.sqrMagnitude > 1e-4f ? new Vector2(-toPilot.y, toPilot.x).normalized : Vector2.right;
        Vector2 best = pos;
        float bestScore = float.MinValue;
        BlinkSpotSafe = true;
        if (!EliteEvasion.Enabled)
        {
            for (int k = 0; k < 6; k++)
            {
                float sign = k % 2 == 0 ? 1f : -1f;
                float dist = Def.blinkDistance * (1f - .15f * (k / 2));
                Vector2 c = ClampGoal(pos + side * sign * dist + Vector2.up * (k / 2) * .3f);
                float score = Clearance(c) - Mathf.Abs((c - seen).magnitude - Def.keepDistance) * .3f;
                if (score > bestScore) { bestScore = score; best = c; }
            }
            return best;
        }
        // either side, three lengths, level / a little up / a little down:
        // never into something that is on its way to that spot
        for (int k = 0; k < 18; k++)
        {
            float sign = k % 2 == 0 ? 1f : -1f;
            float dist = Def.blinkDistance * (1f - .2f * ((k / 2) % 3));
            float lift = k < 6 ? 0f : k < 12 ? .5f : -.5f;
            Vector2 c = ClampGoal(pos + side * sign * dist + Vector2.up * lift);
            float score = Clearance(c) - Mathf.Abs((c - seen).magnitude - Def.keepDistance) * .3f - Mathf.Abs(lift) * .2f;
            var o = EliteEvasion.Hold(this, c, 0f, EliteEvasion.BlinkClearSeconds);
            if (o.Hit) score -= 5f + (EliteEvasion.BlinkClearSeconds - o.hitIn) * 6f;
            if (score <= bestScore) continue;
            bestScore = score;
            best = c;
            BlinkSpotSafe = !o.Hit;
        }
        return best;
    }

    // Whether the last BlinkSpot() found a spot that is.
    public bool BlinkSpotSafe { get; private set; }

    // Distance to the nearest hazard's edge from `at` (capped).
    float Clearance(Vector2 at)
    {
        float best = 3f;
        var live = ClearTarget.Live;
        for (int i = 0; i < live.Count; i++)
        {
            var t = live[i];
            if (t == null || !t.isActiveAndEnabled || t.gameObject == gameObject || !ClearTarget.IsHazard(t.gameObject)) continue;
            float d = ((Vector2)t.transform.position - at).magnitude - t.Radius - Def.hullRadius;
            if (d < best) best = d;
        }
        return best;
    }

    public int Blinks { get; private set; }
    public int Ploughed { get; private set; }

    public void Blink(Vector2 to, bool attack)
    {
        Vector2 from = transform.position;
        EliteSystem.Fx.BlinkBurst(from, Def.ShotColor, Def.cellWorldSize);
        transform.position = new Vector3(to.x, to.y, 0f);
        EliteSystem.Fx.BlinkBurst(to, Def.ShotCore, Def.cellWorldSize * .8f);
        velocity *= .3f;
        blinkCooldown = attack ? 1f : 2.2f;
        planIn = 0f;
        evading = false;
        claim = to;
        Blinks++;
        Physics2D.SyncTransforms();
    }

    // ---- muzzles ------------------------------------------------------------

    public Transform HullTransform => hullTf;

    // The drawing's rotation right now (degrees).
    public float ArtRotation => exitDraw ? exitRot : (Def.turnsToFace ? facing - Def.noseDeg : bank) + lean;

    public Vector2 MuzzleWorld(int i)
    {
        if (Def.muzzles.Length == 0) return transform.position;
        var m = Def.muzzles[Mathf.Clamp(i, 0, Def.muzzles.Length - 1)];
        Vector2 local = Def.PixelToLocal(m.x, m.y) * HullScale;
        return (Vector2)transform.position + Rotate(local, ArtRotation);
    }

    // The way a shot leaves muzzle i (world degrees).
    public float MuzzleDeg(int i)
    {
        if (Def.muzzles.Length == 0) return facing;
        var m = Def.muzzles[Mathf.Clamp(i, 0, Def.muzzles.Length - 1)];
        return m.dir >= 0f ? m.dir + ArtRotation : facing;
    }

    public Vector2 NozzleWorld(int i)
    {
        if (nozzleLocal == null || nozzleLocal.Length == 0) return transform.position;
        return (Vector2)transform.position + Rotate(nozzleLocal[Mathf.Clamp(i, 0, nozzleLocal.Length - 1)] * HullScale, ArtRotation);
    }

    public int NozzleCount => nozzleLocal != null ? nozzleLocal.Length : 0;
    // Nozzle i's mount in the hull's own frame (before scale / rotation), as currently drawn.
    public Vector2 NozzleLocalNow(int i) => nozzleLocal != null && nozzleLocal.Length > 0 ? nozzleLocal[Mathf.Clamp(i, 0, nozzleLocal.Length - 1)] : Vector2.zero;
    public int MountedCell => mountedCell;
    // Where engine i's glow sits in the hull's frame now (tests: it follows the drawn bell).
    public Vector2 GlowLocal(int i) => glows != null && i >= 0 && i < glows.Length && glows[i] != null ? (Vector2)glows[i].transform.localPosition : Vector2.zero;

    // The engine glows / plume mounts sit on the drawn bells of strip cell `cell` (ElitePoint.offsets: the hull banks, lifts off and
    // parks in other drawings, so the bells move); -1: the hover cell's points (a separate parked / lift-off strip). Only when the cell
    // changes; no allocation.
    void MountNozzles(int cell)
    {
        if (cell == mountedCell || nozzleLocal == null) return;
        mountedCell = cell;
        for (int i = 0; i < nozzleLocal.Length; i++)
        {
            nozzleLocal[i] = cell >= 0 ? Def.NozzleLocal(i, cell) : Def.PixelToLocal(Def.nozzles[i].x, Def.nozzles[i].y);
            if (plumes != null && plumes[i] != null) plumes[i].transform.localPosition = nozzleLocal[i];
            if (glows != null && glows[i] != null) glows[i].transform.localPosition = nozzleLocal[i];
        }
    }

    public static Vector2 Rotate(Vector2 v, float deg)
    {
        float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    public bool SightShown => sight != null && sight.enabled;

    // Shows a warning sight line (the Rift Lancer's rail, the siege cannon's lane...) from `from` along `deg`: ONE hairline of
    // a chain of hollow squares (BeamKeyline.SquareSight; whatever width a caller asks for, the cells are at least SquareEliteMin) that blinks gently between LineAlpha and
    // LineAlphaLow with `on` (it only goes out when there is no line to show: length <= 0).
    public void ShowSight(Vector2 from, float deg, float length, bool on) { ShowSight(from, deg, length, on, TelegraphStyle.LineWidth); }

    public void ShowSight(Vector2 from, float deg, float length, bool on, float width)
    {
        if (sight == null) return;
        sight.enabled = length > .01f;
        if (!sight.enabled) return;
        BeamKeyline.SquareSight(sight, from, deg, length, width, Def.ShotColor, on ? TelegraphStyle.LineAlpha : TelegraphStyle.LineAlphaLow);
    }
    // The world side of the sight line's squares as drawn, and its strength (BeamKeyline.Alpha at the line's on-beat), for the tests.
    public float SightWidth => sight != null ? sight.transform.localScale.x : 0f;
    public float SightAlpha => sight != null && sight.enabled ? sight.color.a : 0f;
}
