using System.Collections.Generic;
using UnityEngine;

// RUNS START ARMED (user, 2026-12-20: "unlock all 3 drones right at the start ... arming the drones with pause cards"; docs/three-drone-start.md).
//
// Every run starts with its STARTING DRONES (DroneSquad.StartingFor: 3, or 4 / 5 after a limit break's first / full drone steps):
//   slot 1     the ship's signature drone (DroneStarters), lit the moment the run is flying
//   the rest   picked at the very start of the run from PAUSED! cards -- one pick per berth, three cards each, before the first
//              enemy. The world is frozen exactly as on a pause but FOR FREE (DronePicks.HoldsWorld / FreePress): a start pick never
//              spends a pause, never a reroll's dust, and cannot be skipped without choosing (the berth stays empty until it is).
//
// THE CARDS (Deal): three DIFFERENT drone types for the open berth, each a NEW drone at L1 on a plain Common plate. A type the squad
// already flies is never offered (so the second pick never repeats the first, and never the signature drone), nor one banished, nor a
// type behind a feature flag that is off (DroneTypes.DealPool: the drone_wave2 types appear only with the flag on; with it off the
// pool is the wave-1 one, and a pick that cannot find three FORM drones fills the rest with shot / perk drones so the pick always
// shows three). Real drones come first: a FORM drone (it fires on its own) before a shot or perk module. The Medic and the Shield
// Warden are never offered (docs/drone-redesign-rules.md).
public static class StartPicks
{
    public const int Cards = DronePickDeck.Cards;

    // How many start picks a run with this many starting drones owes: every berth but the signature drone's.
    public static int CountFor(int startingSlots) { return Mathf.Max(0, startingSlots - 1); }

    // Never offered as an opening drone.
    public static bool Allowed(DroneType t)
    {
        return t != DroneType.None && t != DroneType.Medic && t != DroneType.ShieldWarden && !DroneTypes.IsCombo(t);
    }

    static readonly List<DroneType> forms = new List<DroneType>(32), others = new List<DroneType>(32);

    // The three cards for the first open berth (fewer only when the whole pool is spent). Distinct types, all NEW at L1.
    public static PickCard[] Deal(System.Func<float> roll)
    {
        int room = DroneBuild.OpenSlot();
        if (room < 0) return new PickCard[0];
        forms.Clear(); others.Clear();
        foreach (var t in DroneTypes.DealPool)
        {
            if (!Allowed(t) || DroneBuild.Owns(t) || DroneBuild.IsBanished(t) || !DroneWave2.CanDeal(t, room)) continue;
            (DroneTypes.ClassOf(t) == DroneClass.Form ? forms : others).Add(t);
        }
        int n = Mathf.Min(Cards, forms.Count + others.Count);
        var cards = new PickCard[n];
        for (int i = 0; i < n; i++)
        {
            var from = forms.Count > 0 ? forms : others;
            int k = Mathf.Min(from.Count - 1, Mathf.FloorToInt(Mathf.Clamp01(roll()) * from.Count));
            var t = from[k];
            from.RemoveAt(k);
            cards[i] = new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = t, slot = room, from = 0, to = 1 };
        }
        return cards;
    }
}
