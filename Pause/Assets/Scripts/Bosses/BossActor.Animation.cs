using UnityEngine;

// BossActor, continued from BossActor.cs (the many-frame animation).

public partial class BossActor
{
    // ---- the many-frame animation (BossAnim) ----------------------------

    // World-time ages, and a turn each time the sway reverses (the limbs trail, swing through and settle).
    void StepAnimClocks(float dt, float x)
    {
        turnAge += dt; animFireAge += dt; recoilAge += dt;
        StepRichClocks(dt, x);
        float dx = x - lastSwayX;
        lastSwayX = x;
        int dir = dx < -1e-5f ? -1 : dx > 1e-5f ? 1 : 0;
        if (dir != 0 && dir != moveDir)
        {
            if (moveDir != 0) { turnAge = 0f; turnDir = dir; }
            moveDir = dir;
        }
        if (turnAge >= BossAnim.TurnSeconds && turnAge - dt < BossAnim.TurnSeconds) idleFrom = animClock;   // the hover picks up where the turn ends
    }

    void AnimFire(int pose, BossAttack attack = null, int tell = -1)
    {
        if (rich != null) richFire = attack != null ? rich.AttackIndex(boss, attack) : rich.ForTell(boss, tell >= 0 ? tell : 0);
        if (animFireAge > BossAnim.FireRestartSeconds || pose != animPose) animFireAge = 0f;
        animPose = pose;
        recoilPose = pose;
    }

    // The BossAnim drawing for this instant of the fight.
    int ChooseAnim()
    {
        float fireEnd = BossAnim.FireSeconds, recoilEnd = fireEnd + BossAnim.RecoilSeconds;
        bool music = musicRunning && !specialRunning && current != null && musicDirector != null;
        if (music)
        {
            if (animFireAge < fireEnd) return BossAnim.FireAt(animPose, animFireAge);
            // a held stream (the Drake's breath) keeps its release drawings flickering for as long as it pours
            if (fireLeft > 0f) return BossAnim.Fire(animPose, BossAnim.FireFrames - 2 + (Mathf.FloorToInt(animFireAge / (2f * BossArt.Tick)) & 1));
            if (musicDirector.Telling) return BossAnim.TellAt(BossAnim.TellPose(boss, musicDirector.TellPose), musicDirector.TellProgress);
            if (animFireAge < recoilEnd) return BossAnim.RecoilAt(animPose, animFireAge - fireEnd);
        }
        else if (current != null && phase != AttackPhase.Cooldown)
        {
            int pose = BossAnim.PoseFor(boss, current);
            if (phase == AttackPhase.Tell) return BossAnim.TellAt(pose, tellAge / Mathf.Max(.01f, current.tellSeconds));
            if (animFireAge < fireEnd) return BossAnim.FireAt(animPose, animFireAge);
            // lasers burn and hazards rage on the released drawing; between volleys / pattern waves it is wound up again
            if (phase == AttackPhase.Beams || phase == AttackPhase.Hazards)
                return BossAnim.Fire(pose, BossAnim.FireFrames - 2 + (Mathf.FloorToInt(animFireAge / (3f * BossArt.Tick)) & 1));
            return BossAnim.Tell(pose, BossAnim.TellFrames - 1);
        }
        else if (recoilAge < BossAnim.RecoilSeconds) return BossAnim.RecoilAt(recoilPose, recoilAge);
        if (hitAge < BossAnim.HitSeconds) return BossAnim.HitAt(hitAge);
        if (turnAge < BossAnim.TurnSeconds) return BossAnim.TurnAt(turnDir, turnAge);
        return BossAnim.IdleAt(animClock - idleFrom);
    }

    Sprite animSprite;
    int animSpriteFrame = -1;
    BossDef animSpriteBoss;

    void ApplyAnim()
    {
        if (!animated || mode != Mode.Fighting || body == null) { AnimFrame = -1; if (decal != null) decal.enabled = false; return; }
        // an attack that has just ended settles (the recoil), from this very frame
        if (phase == AttackPhase.Cooldown && lastPhase != AttackPhase.Cooldown) { recoilAge = 0f; recoilPose = animPose; }
        lastPhase = phase;
        if (rich != null) { ApplyRich(); return; }
        int f = ChooseAnim();
        AnimFrame = f;
        if (f != animSpriteFrame || !ReferenceEquals(animSpriteBoss, boss) || animSprite == null)
        {
            animSprite = BossAnim.Sprite(boss, f);
            animSpriteFrame = f; animSpriteBoss = boss;
        }
        body.sprite = animSprite;
        if (decal != null)
        {
            var d = damageStage > 0 ? BossAnim.Decal(boss, damageStage, BossArt.FrameAt(BossArt.DamageIdleTicksFor(boss), animClock, true)) : null;
            decal.enabled = d != null && body.enabled;
            if (decal.enabled) decal.sprite = d;
        }
    }

    void RefreshWhite()
    {
        if (white == null) return;
        bool on = whiteLeft > 0f && body.enabled && mode == Mode.Fighting;
        white.enabled = on;
        if (!on) return;
        white.sprite = body.sprite;
        white.color = new Color(1f, 1f, 1f, whitePeak * Mathf.Clamp01(whiteLeft / BossImpact.WhiteSeconds));
    }

    // Test / atlas log reads.
    public float WhiteAlpha => white != null && white.enabled ? white.color.a : 0f;

    // The tell's charge gathering at each part about to fire (a ring closing
    // in, a core growing on 2s), and the muzzle flash at each part that just
    // fired -- placed on the drawing now on screen.
    void RefreshGlows()
    {
        bool fighting = mode == Mode.Fighting && current != null && current.parts != null;
        // (a special in progress is told and fired like a timed attack: all its parts charge, then flash)
        bool music = fighting && musicRunning && !specialRunning && musicDirector != null;
        bool flashing = fighting && (phase == AttackPhase.Volleys || phase == AttackPhase.Pattern) && fireLeft > 0f;
        bool telling = fighting && (music ? musicDirector.Telling && !flashing : phase == AttackPhase.Tell);
        int n = fighting ? Mathf.Min(MaxParts, current.parts.Length) : 0;
        float k = !telling ? 0f : music ? musicDirector.TellProgress : Mathf.Clamp01(tellAge / Mathf.Max(.05f, current.tellSeconds));
        int chargeMask = music ? musicDirector.TellMask(current.parts) : -1;
        int step = Mathf.FloorToInt(tellAge / (2f * BossArt.Tick));
        for (int i = 0; i < MaxParts; i++)
        {
            var c = charges[i];
            var r = rings[i];
            bool on = i < n && current.parts[i] >= 0 && ((telling && (chargeMask & (1 << i)) != 0) || (flashing && (firedMask & (1 << i)) != 0));
            c.enabled = on;
            r.enabled = on && telling;
            if (!on) continue;
            float inten = music ? musicDirector.Intensity : BossTelegraphStyle.NonMusicIntensity;
            float glow = BossTelegraphStyle.MuzzleAlpha(inten), glowSize = BossTelegraphStyle.MuzzleSize(inten);
            c.color = new Color(1f, 1f, 1f, glow);
            r.color = new Color(1f, 1f, 1f, glow);
            Vector2 local = PartLocal(current.parts[i], BodyFrame, current);
            var at = new Vector3(local.x, local.y, 0f);
            c.transform.localPosition = at;
            if (telling)
            {
                float size = Mathf.Lerp(BossConfig.ChargeMinSize, BossConfig.ChargeMaxSize, Mathf.Floor(k * 4f) / 4f) *
                             (step % 2 == 0 ? 1f : .86f);
                c.sprite = BossArt.Shot(boss, BossArt.Charge);
                c.transform.localScale = Vector3.one * size * glowSize;
                // the ring closes in on the part in hard steps
                r.sprite = BossAttackFx.Get(boss, BossAttackFx.Ring);
                r.transform.localPosition = at;
                r.transform.localScale = Vector3.one * Mathf.Lerp(1.1f, .45f, Mathf.Floor(k * 3f) / 3f);
            }
            else
            {
                int f = fireLeft > BossArt.FireTicks * BossArt.Tick * .5f ? 0 : 1;
                c.sprite = BossAttackFx.Get(boss, BossAttackFx.Flash0 + f);
                c.transform.localScale = Vector3.one * BossConfig.MuzzleFlashSize * glowSize;
            }
        }
    }
}
