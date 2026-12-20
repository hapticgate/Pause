using UnityEngine;

// BossActor, continued from BossActor.cs: the rich PixelLab animation (BossRichAnim). One SpriteRenderer swap a frame, no allocation:
// the frame is an int, the sprite a cached array slot.
public partial class BossActor
{
    // The attack animation clips of the fight's current moment are read through these (tests, previews).
    public BossRichAnim.Set Rich => rich;
    public int RichFrame { get; private set; } = -1;
    public int RichAttack => richFire;
    public bool Enraged => enrageDone;
    public bool EnrageActive => rich != null && enrageAge < rich.enrage.Seconds(BossRichAnim.EnrageTicks);

    // Where a part's muzzle is: with the rich animation on, on the attack's own fire drawing (BossEmitterTable.RichPoints, measured by
    // measure_emitters.py on the rich fire frames; the windup gathers its charge there too); else on the legacy drawing `frame`.
    Vector2 PartLocal(int part, int frame, BossAttack attack)
    {
        if (rich == null || mode != Mode.Fighting || attack == null) return BossEmitters.Local(boss, part, frame);
        bool song = musicRunning && !specialRunning && ReferenceEquals(attack, current) && musicDirector != null;
        int a = song ? richFire : rich.AttackIndex(boss, attack);
        return BossEmitters.LocalRich(boss, part, a, frame);
    }

    // BeginFight: a fresh fight. It lunges in as it takes its place.
    void BeginRich()
    {
        richFire = 0; lungeAge = enrageAge = 99f; richVel = 0f; richIdleClock = 0f;
        richLastX = transform.position.x;
        enrageDone = enragePending = false;
        RichFrame = -1;
        if (rich != null && rich.lunge.Has) lungeAge = 0f;
    }

    // The last third of the fight (hearts left * 3 <= its hearts): the enrage plays once, as soon as no attack is in the way.
    void CheckEnrage(int left)
    {
        if (rich == null || enrageDone || left <= 0) return;
        if (left * 3 <= BossConfig.HeartsForWorld(World)) { enrageDone = true; enragePending = rich.enrage.Has; }
    }

    // World-time clocks of the rich animation (StepAnimClocks): the lunge and enrage ages, the idle loop (faster once enraged),
    // the sway velocity (smoothed so the lean does not flicker at the sway's turns).
    void StepRichClocks(float dt, float x)
    {
        if (rich == null || dt <= 0f) return;
        lungeAge += dt; enrageAge += dt;
        richIdleClock += dt * (enrageDone ? BossRichAnim.EnragedIdleRate : 1f);
        float v = (x - richLastX) / dt;
        richLastX = x;
        richVel += (v - richVel) * Mathf.Min(1f, dt * 10f);
    }
    float richLastX;

    // The rich frame for this instant of the fight (an index into rich.sprites). Mirrors ChooseAnim's priorities: an attack's
    // sequence first (windup over the real telegraph -> fire from the volley -> recover in the cooldown), then the enrage, the
    // lunge, the flinch (never over an attack, so a windup stays readable), the drift, the idle loop.
    int ChooseRich()
    {
        var s = rich;
        float fireSec = s.fire[Mathf.Clamp(richFire, 0, s.fire.Length - 1)].Seconds(BossRichAnim.FireTicks);
        bool music = musicRunning && !specialRunning && current != null && musicDirector != null;
        // a pending enrage starts at once unless shots are leaving; it plays through (once, about a second) over a windup, never over the shots
        // (a beam or hazard that re-fires every frame keeps animFireAge near zero: only a volley's own first frames hold it off)
        bool volleyLeaving = animFireAge < fireSec && (phase == AttackPhase.Volleys || phase == AttackPhase.Pattern);
        if (enragePending && !volleyLeaving) { enragePending = false; enrageAge = 0f; }
        if (enrageAge < s.enrage.Seconds(BossRichAnim.EnrageTicks) && !volleyLeaving) return s.enrage.Held(enrageAge, BossRichAnim.EnrageTicks);
        if (music)
        {
            var fire = s.fire[richFire];
            if (animFireAge < fireSec) return fire.Held(animFireAge, BossRichAnim.FireTicks);
            // a held stream (the Drake's breath) flickers its last two drawings for as long as it pours
            if (fireLeft > 0f) return fire.first + Mathf.Max(0, fire.count - 2) + (Mathf.FloorToInt(animFireAge / (2f * BossArt.Tick)) & 1) % Mathf.Min(2, fire.count);
            if (musicDirector.Telling)
            {
                richFire = s.ForTell(boss, musicDirector.TellPose);   // (so the recover that follows is this attack's)
                return s.windup[richFire].Progress(musicDirector.TellProgress);
            }
            var rec = s.recover[richFire];
            if (!enragePending && animFireAge < fireSec + rec.Seconds(BossRichAnim.RecoverTicks)) return rec.Held(animFireAge - fireSec, BossRichAnim.RecoverTicks);
        }
        else if (current != null && phase != AttackPhase.Cooldown)
        {
            int a = s.AttackIndex(boss, current);
            if (phase == AttackPhase.Tell) { richFire = a; return s.windup[a].Progress(tellAge / Mathf.Max(.01f, current.tellSeconds)); }
            var fire = s.fire[richFire];
            if (animFireAge < fireSec) return fire.Held(animFireAge, BossRichAnim.FireTicks);
            // lasers burn and hazards rage on the released drawing; between volleys / pattern waves it is wound up again
            if (phase == AttackPhase.Beams || phase == AttackPhase.Hazards)
                return fire.first + Mathf.Max(0, fire.count - 2) + (Mathf.FloorToInt(animFireAge / (3f * BossArt.Tick)) & 1) % Mathf.Min(2, fire.count);
            return s.windup[a].At(s.windup[a].count - 1);
        }
        else
        {
            var rec = s.recover[richFire];
            // (a pending enrage cuts the recover short: later loops cool down for less than a recover takes, and it would never get its turn)
            if (!enragePending && recoilAge < rec.Seconds(BossRichAnim.RecoverTicks)) return rec.Held(recoilAge, BossRichAnim.RecoverTicks);
        }
        // the enrage waits for a free moment, then plays through once
        if (enragePending) { enragePending = false; enrageAge = 0f; }
        if (enrageAge < s.enrage.Seconds(BossRichAnim.EnrageTicks)) return s.enrage.Held(enrageAge, BossRichAnim.EnrageTicks);
        if (lungeAge < s.lunge.Seconds(BossRichAnim.LungeTicks)) return s.lunge.Held(lungeAge, BossRichAnim.LungeTicks);
        if (hitAge < s.hurt.Seconds(BossRichAnim.HurtTicks)) return s.hurt.Held(hitAge, BossRichAnim.HurtTicks);
        // the drift: the faster it sweeps sideways, the further into the lean (the sway's own turns pass through the idle)
        float top = boss != null ? Mathf.Max(.01f, boss.swayX * boss.freqX * 2f * Mathf.PI) : 1f;
        float lean = Mathf.Abs(richVel) / top;
        if (lean > BossRichAnim.DriftFrom)
        {
            var d = richVel < 0f ? s.driftLeft : s.driftRight;
            if (d.Has) return d.Progress((lean - BossRichAnim.DriftFrom) / (1f - BossRichAnim.DriftFrom));
        }
        return s.idle.Loop(richIdleClock, BossRichAnim.IdleTicks);
    }

    // The sprite on screen; the damage decal (BossAnim.Decal, registered to the body cell) rides on top, lighter while an attack
    // pose has moved the limbs off the idle registration the decal was painted on.
    void ApplyRich()
    {
        AnimFrame = -1;
        int f = ChooseRich();
        RichFrame = f;
        // an enrage cut off by the shots leaving is over (it plays once, never resumes after the volley)
        if (enrageAge > 0f && enrageAge < 99f && !(f >= rich.enrage.first && f < rich.enrage.first + rich.enrage.count)) enrageAge = 99f;
        if (f != animSpriteFrame || !ReferenceEquals(animSpriteBoss, boss) || animSprite == null)
        {
            animSprite = rich.Sprite(f);
            animSpriteFrame = f; animSpriteBoss = boss;
        }
        body.sprite = animSprite;
        if (decal != null)
        {
            var d = damageStage > 0 ? BossAnim.Decal(boss, damageStage, BossArt.FrameAt(BossArt.DamageIdleTicksFor(boss), animClock, true)) : null;
            decal.enabled = d != null && body.enabled;
            if (decal.enabled)
            {
                decal.sprite = d;
                bool pose = IsAttackFrame(f);
                decal.color = new Color(1f, 1f, 1f, pose ? .55f : 1f);
            }
        }
    }

    // Is frame f one of an attack's windup / fire / recover (not idle, drift, lunge, hurt, enrage)?
    bool IsAttackFrame(int f) => f >= rich.enrage.first + rich.enrage.count;
}
