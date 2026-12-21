using UnityEngine;

// Frost's five elites as mini-boss fights (Codex's flight strips, Art/Enemies/Elite/Frost/), each its own brain and attack. The rules
// they share: none of them follows the pilot -- they keep their distance and antagonise; each throws HAZARDS in Frost's own material
// (ice, cold: shards, slabs, icicles, frost mines, a cold fog; the cue colours are Frost's, never pink); every attack is telegraphed
// and its aim LOCKS at the tell. They launch from Frost's ground sites (hangar, rigbay, padring, crawlerbay, hatch), and the backdrop
// brings one of the kind into view when none is (FrostDirector.BringHome).
//
//   Rimebreaker       icebreaker / ice_run        (hangar)     rammer: an ice-crack lane is drawn down a fixed column (1, 3, 2), then it
//                                                   ploughs the whole board to the bottom of the view (rocks break, no heart lost),
//                                                   U-turns up the nearer rail and rests at the top. Hurt: runs in pairs, then triples
//   Floe Harrower     barge / floe_barge          (crawlerbay) sweeper: holds high on the far side of the pilot, working a flank per beat;
//                                                   floe_cast (a slab row with a gap + a lance down it) and, between casts, single slabs
//                                                   that skid diagonally and bounce off one rail
//   Cryo Siren        hopper / frost_bloom        (rigbay)     sniper: three fixed perches (left, right, centre), one bloom each, a short
//                                                   VISIBLE hop between them with a blink trail; orb -> shard ring, a beam on the
//                                                   centre perch; two orbs once hurt, a beam every cast at the last heart
//   Glacier Tender    carrier / tender_rig        (hatch)      summoner: hangs near the top over a scripted spot; tethered ice drones (pair,
//                                                   trio, all four) that also drop frost mines on the pilot's lane; a cold fog vent
//   Whiteout Sentinel patrol / icicle_barrage     (padring)    anchor: patrols straight legs across the TOP and fires at the ends; ice
//                                                   plates soak hits and spray shards; stripped, it calls down an ICICLE BARRAGE down
//                                                   marked lanes with one safe one (the script says how many, how fast)
//
// None of them leaves the view (no Roams; only a scripted last-heart exit may). Each plays a script (docs/elites/elite-scripts.md) from its
// def json: move tokens the brains read in OnScriptMove, attack variants the attacks read by name (VariantName).
// See docs/enemy-behaviours.md ("Frost elites") for the design.

// ---- shared bits ---------------------------------------------------------------------------------------------------------------

public static class FrostFlight
{
    // World y at which an elite is wholly above the view / wholly below it.
    public static float AboveY(EliteDef def) => EliteSystem.ViewTop + def.cellWorldSize * .7f;
    public static float BelowY(EliteDef def) => EliteSystem.ViewBottom - def.cellWorldSize * .8f;
    // Where an ice run ends: on the floor of the view (KeepInView holds a ship at ViewBottom + .6 hull).
    public static float RunEndY(EliteDef def) => EliteSystem.ViewBottom + def.hullRadius * .6f + .2f;
    // The x range a ship's centre may keep between the rails.
    public static float Edge(EliteDef def, float margin) => Mathf.Max(0f, EliteSystem.RailEdge - def.hullRadius - margin);

    // The script side of the attacks: a variant is a tag as well as a set of numbers. "Declares" is true when the elite's script has any
    // variant by that name prefix (a scripted elite picks its attack by the step; an unscripted one keeps its old counter).
    public static bool Is(string name, string prefix) => !string.IsNullOrEmpty(name) && name.StartsWith(prefix, System.StringComparison.Ordinal);

    public static bool Declares(EliteShip s, string prefix)
    {
        var v = s != null && s.Script != null ? s.Script.Data.variants : null;
        if (v == null) return false;
        for (int i = 0; i < v.Length; i++) if (Is(v[i].name, prefix)) return true;
        return false;
    }
}

// ---- the five elites: one file per family (brain, then attacks), FrostElites.Rimebreaker.cs, .FloeHarrower.cs, .CryoSiren.cs,
// .GlacierTender.cs, .WhiteoutSentinel.cs ---------------------------------------------------------------------------------------

// A Glacier Tender's drone: marks the Frost fighter as its mother's (it is
// flown by DroneDeployAttack.Passive) and gives SpawnSpace its footprint.
public class EliteDrone : MonoBehaviour, IMovementFootprint
{
    public EliteShip mother;
    public int slot;

    public Rect SweptBounds(Vector2 center, Vector2 half, float from, float to)
    {
        float own = 3f * to;
        return Rect.MinMaxRect(center.x - half.x - own, center.y - half.y - own, center.x + half.x + own, center.y + half.y + own);
    }

    public bool SelfSteering => true;

    // Its Tender went down: the drone goes too (a blast, nothing paid -- not a shot, a body).
    public static void Scuttle(GameObject go) { EliteShip.FriendlyKill(go, false); }
}
