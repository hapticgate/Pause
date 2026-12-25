using UnityEngine;

// EliteShip, continued: WHO CAN HIT IT, decided from what is on screen (user, 2026-12-24: elites drawn at full size that the
// guns ignored were frustrating). The one rule: if it looks like it is in the fight, it can be hit.
//
//   HITTABLE      guns, drones, ultimates and the pause blink. In the play layer as ever; also while it sweeps in, breaks off,
//                 leaves, boosts away or climbs off its dock, from the moment its hull is inside the view until it has left it.
//   FAR BELOW     parked, the first half of a lift-off and the bottom of a DiveLoop: drawn small, dim, behind gameplay, with no
//                 health bar, and not a target.
//   CONTACT       unchanged: the hull hurts the pilot (and is hurt by rails, bodies and hostile fire) only once it has JOINED
//                 the fight. Shots land on it on the way in and out; flying into it then does nothing.
public partial class EliteShip
{
    // The share of a lift-off from which it reads as in play (about .65 of its flying size, nearly full colour): early hits.
    public const float LiftHitShare = .5f;
    // A DiveLoop this deep (0 flying height .. 1 by the ground) is far below: hazy, behind gameplay, out of reach.
    public const float FarDepth = .5f;

    // Its hull is inside the view (at least a quarter of it, at an edge).
    public bool InView
    {
        get
        {
            Vector2 p = transform.position;
            float r = Def.hullRadius * .5f;
            return Mathf.Abs(p.x) <= EliteSystem.ViewHalfWidth + r && p.y <= EliteSystem.ViewTop + r && p.y >= EliteSystem.ViewBottom - r;
        }
    }

    // May the pilot's weapons hit it right now?
    public bool Hittable
    {
        get
        {
            switch (State)
            {
                case EliteState.Dead:
                case EliteState.Parked: return false;
                case EliteState.LiftOff: return glide.K >= LiftHitShare && InView;
                case EliteState.Hide: return hidePhase != 1 && InView;
                case EliteState.Retreat: return !EscapeBoosting || (exitDepth < FarDepth && InView);
                default: return !offstage || InView;   // (a roamer over the rails is still on screen)
            }
        }
    }

    // It has joined the fight: its body hurts and can be hurt by the board.
    public bool ContactLive => InPlay && !offstage && !EscapeBoosting;

    bool armed, reachOn, contactOn;
    int entryShadowId;
    public int EntryShadowId { set { entryShadowId = value; } }

    // The collider, tag, target, footprint and health bar follow the two rules above. Called after every step and at each
    // change of state; touches nothing (and allocates nothing) while neither answer changes.
    void SyncReach()
    {
        if (State == EliteState.Dead) return;
        bool hit = Hittable, contact = ContactLive;
        if (hit && !armed) Arm();
        // (a body already over the pilot when it joins: the collider is re-armed so the contact is delivered then)
        if (contact && !contactOn && col.enabled) col.enabled = false;
        bool changed = hit != reachOn;
        reachOn = hit;
        contactOn = contact;
        string wanted = hit ? "Enimey" : "Untagged";
        if (!gameObject.CompareTag(wanted)) gameObject.tag = wanted;
        if (col.enabled != hit) col.enabled = hit;
        if (target != null && target.enabled != hit) target.enabled = hit;
        if (footprint != null && footprint.enabled != contact) footprint.enabled = contact;
        if (changed && Bar != null) Bar.Refresh();   // (the health bar shows exactly while it can be hit)
    }

    // The first time it can be hit: the lock-on target, its health bar (or hearts) and the atlas log.
    void Arm()
    {
        armed = true;
        target = ClearTarget.Ensure(gameObject);
        target.SetRadius(Def.hullRadius);
        target.Elite = this;
        if (barMode) AttachHpBar();   // (enemy_hp_bars: a persistent health bar over the hull instead of orbiting hearts)
        else if (heartsView == null)
        {
            heartsView = gameObject.AddComponent<EliteHearts>();
            heartsView.Bind(this);
        }
        AtlasLog.Discover(gameObject);
        HeartAtlasLog.Meet(Shell);   // its heart layers, now that its hearts show
    }

    void CancelEntryShadow()
    {
        if (entryShadowId != 0) EntryShadows.Cancel(entryShadowId);
        entryShadowId = 0;
    }

    // A lift-off sent home before it joined: it eases up to its flying size as it goes, never popping.
    void GrowIn(float dt)
    {
        if (hullBase >= 1f) return;
        SetHullScale(Mathf.MoveTowards(hullBase, 1f, 1.5f * dt));
        hull.color = Color.Lerp(hull.color, Color.white, 1f - Mathf.Exp(-6f * dt));
    }
}
