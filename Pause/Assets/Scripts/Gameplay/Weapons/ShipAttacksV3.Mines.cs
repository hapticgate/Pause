using UnityEngine;

// ShipAttackRunner's v3 main attacks, continued from ShipAttacksV3.cs (proximity mines and limpets).

public partial class ShipAttackRunner
{
    // ---------------------------------------------------- proximity mines

    void StepMines(AttackRun run, AttackV3 v, float dt)
    {
        var l = run.loadout;
        Rect view = ShipTargets.View();
        float w = 1f / Mathf.Max(1, l.shots);
        float blastR = ShipSignatures2.MineBlastAt(l.weaponLevel);   // Saboteur's signature: bigger from level 2 ...
        // the wires: armed mines this close are joined, and the blast runs along them (from level 4 they reach further)
        float wireReach = ShipSignatures2.MinesChainAt(l.weaponLevel) ? ShipSignatures2.MineChainReach : MineWireReach;
        var lines = Links;
        ShipTargets.Collect(targets);
        int live = 0, kills = 0;
        v.clock += dt;
        var limpetHost = LimpetHost(view, v.count > 0 ? v.pos[0] : Vector3.zero);
        for (int i = 0; i < v.count; i++)
        {
            if (v.phase[i] != 1 && v.phase[i] != 2 && v.phase[i] != 4) continue;
            // a mine holding its spot when a boss or elite shows up goes for it (not one a neighbour's blast has set off)
            if (v.phase[i] == 2 && limpetHost != null && v.chain[i] <= 0f && LimpetTakes(limpetHost, i)) Latch(v, i, limpetHost, view);
            v.at[i] += dt;
            if (v.n[i] == 1)
            {
                if (StepLimpet(run, v, i, dt, view, lines)) live++;
                continue;
            }
            var s = v.fx[i];
            bool drawn = s != null && s.Active && s.Run == run;
            if (v.phase[i] == 1)
            {
                // the launch: nose to its spot, eased
                float k = Mathf.Clamp01(v.at[i] / MineFlight);
                float e = 1f - (1f - k) * (1f - k);
                v.pos[i] = Vector3.Lerp(v.from[i], v.to[i], e);
                if (k >= 1f) { v.phase[i] = 2; UltimateAudio.Hit(ship, "arm"); }
            }
            if (drawn) s.transform.position = v.pos[i];

            bool offscreen = view.width < 100f && v.pos[i].y < view.yMin - .3f;
            if (v.at[i] >= MineLife || offscreen) { Fizzle(v, i); continue; }
            live++;
            if (v.phase[i] != 2) continue;
            bool trip = false;
            if (v.chain[i] > 0f)
            {
                // set off by a neighbour's blast: goes a beat later
                v.chain[i] -= dt;
                trip = v.chain[i] <= 0f;
            }
            else for (int k = 0; k < targets.Count && !trip; k++)
            {
                var t = targets[k];
                if (t == null || !t.isActiveAndEnabled || !ShipTargets.IsThreat(t)) continue;
                Vector2 d = t.transform.position - v.pos[i];
                float r = MineTrigger + t.Radius * .5f;
                trip = d.sqrMagnitude <= r * r;
            }
            if (!trip) continue;
            Vector3 at = v.pos[i];
            Fizzle(v, i);
            Burst(run, at, 1.8f * blastR / MineBlast);   // the burst drawing follows the blast radius
            UltimateAudio.Hit(ship, "detonate");
            {
                // the blast runs along the wires and sets off the armed mines on them, a beat apart (each still blows
                // for its own share); the wire burns as it goes
                for (int j = 0; j < v.count; j++)
                {
                    // armed, or landing this very frame (a mine laid on top of a target trips the moment it lands)
                    bool armed = v.phase[j] == 2 || (v.phase[j] == 1 && v.at[j] + dt >= MineFlight);
                    if (j == i || !armed || v.chain[j] > 0f) continue;
                    if (((Vector2)(v.pos[j] - at)).sqrMagnitude > wireReach * wireReach) continue;
                    v.chain[j] = ShipSignatures2.MineChainDelay;
                    lines.Burn(at, v.pos[j], ShipSignatures2.MineChainDelay);
                }
            }
            for (int k = 0; k < targets.Count; k++)
            {
                var t = targets[k];
                if (t == null || !t.isActiveAndEnabled) continue;
                Vector2 d = t.transform.position - at;
                // a boss or an elite keeps the level 0 reach
                float r = (Special(t.gameObject) ? MineBlast : blastR) + t.Radius * .5f;
                if (d.sqrMagnitude > r * r) continue;
                if (ShipAttackHits.Hit(t.gameObject, ship, w, ref run.budget, HitKind.Ultimate)) kills++;
            }
            CameraKick.Kick(.02f);
        }
        DrawMineWires(v, wireReach, lines);
        if (ShipSignatures2.MinesChainAt(l.weaponLevel)) DrawLimpetWires(v, lines);
        if (live == 0) run.active = false;
    }

    // ---- limpet mines

    // Where the stuck limpets sit now (tests and previews); returns how many were written.
    public int LimpetSpots(Vector3[] into)
    {
        int c = 0;
        for (int r = 0; r < runs.Length; r++)
        {
            var v = runs[r] != null ? runs[r].v3 : null;
            if (v == null) continue;
            for (int i = 0; i < v.count && c < into.Length; i++)
                if (v.phase[i] == 4) into[c++] = v.pos[i];
        }
        return c;
    }

    // The boss on screen, else the nearest elite on screen: whatever a mine can stick to. Null: plain proximity mines.
    ClearTarget LimpetHost(Rect view, Vector3 from)
    {
        var liveList = ClearTarget.Live;
        ClearTarget best = null;
        bool bestBoss = false;
        float bestSq = float.MaxValue;
        for (int i = 0; i < liveList.Count; i++)
        {
            var t = liveList[i];
            if (!LimpetHostOk(t, view)) continue;
            bool boss = ShipTargets.IsBossTarget(t);
            if (!boss && !t.TryGetComponent<EliteShip>(out _)) continue;
            float sq = ((Vector2)(t.transform.position - from)).sqrMagnitude;
            if ((boss && !bestBoss) || (boss == bestBoss && sq < bestSq)) { best = t; bestBoss = boss; bestSq = sq; }
        }
        return best;
    }

    // A boss takes every mine; an elite takes every other one and the rest stay proximity mines for what is around it.
    static bool LimpetTakes(ClearTarget host, int i) { return ShipTargets.IsBossTarget(host) || (i & 1) == 0; }

    static bool LimpetHostOk(ClearTarget t, Rect view)
    {
        if (t == null || !t.isActiveAndEnabled || !ShipTargets.IsHazard(t)) return false;
        view.yMax += .4f;
        return view.Contains(t.transform.position);
    }

    static readonly System.Collections.Generic.List<Renderer> hullParts = new System.Collections.Generic.List<Renderer>(8);

    // Half the hull's size (its collider, else its drawings, else its target radius).
    static Vector2 HullHalf(ClearTarget host)
    {
        Bounds b;
        var col = host.GetComponentInChildren<Collider2D>();
        if (col != null && col.enabled) b = col.bounds;
        else
        {
            host.GetComponentsInChildren(false, hullParts);
            bool any = false;
            b = new Bounds(host.transform.position, Vector3.zero);
            for (int i = 0; i < hullParts.Count; i++)
            {
                if (hullParts[i] == null || !hullParts[i].enabled) continue;
                if (!any) { b = hullParts[i].bounds; any = true; } else b.Encapsulate(hullParts[i].bounds);
            }
            hullParts.Clear();
            if (!any) return new Vector2(host.Radius, host.Radius);
        }
        return new Vector2(Mathf.Max(.3f, b.extents.x), Mathf.Max(.3f, b.extents.y));
    }

    // Sends mine i to a point of the host's hull (a different one for every mine: a golden-angle spread over the hull,
    // dealt out of order so the ripple crosses it), from where it is now.
    void Latch(AttackV3 v, int i, ClearTarget host, Rect view)
    {
        const int Spots = 12;
        int k = (i * 5) % Spots;
        float r = Mathf.Sqrt((k + .5f) / Spots), ang = k * 2.39996f;
        Vector2 half = HullHalf(host);
        Vector3 off = new Vector3(Mathf.Cos(ang) * r * .85f * half.x, Mathf.Sin(ang) * r * .7f * half.y, 0f);
        if (view.width < 100f) off.y = Mathf.Min(off.y, view.yMax - .3f - host.transform.position.y);
        v.tgt[i] = host;
        v.n[i] = 1;   // a limpet (the host reference alone cannot say: a destroyed host reads as null)
        v.to[i] = off;
        v.from[i] = v.pos[i];
        v.at[i] = 0f;
        v.phase[i] = 1;
        if (v.fx[i] != null && v.fx[i].Active && v.fx[i].Run == v.owner) v.fx[i].transform.localScale = Vector3.one * LimpetScale;
    }

    // One limpet: flies to its hull point, rides the host, blows in its turn as a hit of its own. False once it is gone.
    bool StepLimpet(AttackRun run, AttackV3 v, int i, float dt, Rect view, ShipLinkLines lines)
    {
        var host = v.tgt[i];
        if (!LimpetHostOk(host, view) || v.at[i] > MineLife * 2f) { Fizzle(v, i); return false; }   // gone: nothing left behind
        Vector3 spot = host.transform.position + v.to[i];
        if (v.phase[i] == 1)
        {
            float k = Mathf.Clamp01(v.at[i] / LimpetFlight);
            float e = 1f - (1f - k) * (1f - k);
            v.pos[i] = Vector3.Lerp(v.from[i], spot, e);
            if (k >= 1f)
            {
                v.phase[i] = 4;
                v.fuse[i] = Mathf.Max(v.clock + LimpetSettle, v.nextBlow);
                v.nextBlow = v.fuse[i] + LimpetBlowGap(run.loadout.weaponLevel);
            }
        }
        else v.pos[i] = spot;
        var s = v.fx[i];
        if (s != null && s.Active && s.Run == run) s.transform.position = v.pos[i];
        if (v.phase[i] != 4 || v.clock < v.fuse[i]) return true;

        Vector3 at = v.pos[i];
        float gap = LimpetBlowGap(run.loadout.weaponLevel);
        int next = -1;
        for (int j = 0; j < v.count; j++)
            if (j != i && v.phase[j] == 4 && v.tgt[j] != null && v.fuse[j] > v.fuse[i] && (next < 0 || v.fuse[j] < v.fuse[next])) next = j;
        if (next >= 0 && ShipSignatures2.MinesChainAt(run.loadout.weaponLevel)) lines.Burn(at, v.pos[next], gap);
        Fizzle(v, i);
        Burst(run, at, 1f);
        UltimateAudio.Hit(ship, "detonate");
        ShipAttackHits.Hit(host.gameObject, ship, LimpetWeight(run.loadout.shots), ref run.budget, HitKind.Ultimate);
        // ordinary bodies caught in the blast die as ever (the boss or elite itself took its one hit above)
        float blastR = ShipSignatures2.MineBlastAt(run.loadout.weaponLevel);
        for (int k = 0; k < targets.Count; k++)
        {
            var t = targets[k];
            if (t == null || !t.isActiveAndEnabled || t == host || Special(t.gameObject)) continue;
            float r = blastR + t.Radius * .5f;
            if (((Vector2)(t.transform.position - at)).sqrMagnitude > r * r) continue;
            ShipAttackHits.Hit(t.gameObject, ship, LimpetWeight(run.loadout.shots), ref run.budget, HitKind.Ultimate);
        }
        CameraKick.Kick(.02f);
        return false;
    }

    // Level 4: the stuck mines are wired to each other in the order they will blow.
    void DrawLimpetWires(AttackV3 v, ShipLinkLines lines)
    {
        int drawn = 0;
        for (int i = 0; i < v.count && drawn < MineWireCap; i++)
        {
            if (v.phase[i] != 4) continue;
            int next = -1;
            for (int j = 0; j < v.count; j++)
                if (j != i && v.phase[j] == 4 && v.fuse[j] > v.fuse[i] && (next < 0 || v.fuse[j] < v.fuse[next])) next = j;
            if (next < 0) continue;
            if (lines.Link(ShipLinkLines.Kind.Wire, v.pos[i], v.pos[next], .05f, .05f,
                    ShipLinkLines.WireWidth, ShipLinkLines.WireColor, .04f, i * 5 + next)) drawn++;
        }
    }

    // A faint wire between each armed mine and its nearest armed neighbour in reach (one wire per pair), capped.
    void DrawMineWires(AttackV3 v, float reach, ShipLinkLines lines)
    {
        int drawn = 0;
        for (int i = 0; i < v.count && drawn < MineWireCap; i++)
        {
            if (v.phase[i] != 2) continue;
            int best = -1;
            float bestSq = reach * reach;
            for (int j = 0; j < v.count; j++)
            {
                if (j == i || v.phase[j] != 2) continue;
                float sq = ((Vector2)(v.pos[j] - v.pos[i])).sqrMagnitude;
                if (sq <= bestSq) { bestSq = sq; best = j; }
            }
            if (best < 0) continue;
            if (best < i && NearestMine(v, best, reach) == i) continue;   // the pair is drawn from the lower index
            if (lines.Link(ShipLinkLines.Kind.Wire, v.pos[i], v.pos[best], .12f, .12f,
                    ShipLinkLines.WireWidth, ShipLinkLines.WireColor, .05f, i * 5 + best)) drawn++;
        }
    }

    static int NearestMine(AttackV3 v, int i, float reach)
    {
        int best = -1;
        float bestSq = reach * reach;
        for (int j = 0; j < v.count; j++)
        {
            if (j == i || v.phase[j] != 2) continue;
            float sq = ((Vector2)(v.pos[j] - v.pos[i])).sqrMagnitude;
            if (sq <= bestSq) { bestSq = sq; best = j; }
        }
        return best;
    }

    static void Fizzle(AttackV3 v, int i)
    {
        v.phase[i] = 3;
        if (v.fx[i] != null && v.fx[i].Active && v.fx[i].Run == v.owner) v.fx[i].Stop();
        v.fx[i] = null;
    }
}
