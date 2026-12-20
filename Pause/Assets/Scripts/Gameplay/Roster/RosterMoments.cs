using UnityEngine;

// THE EVOLUTION / FUSION MOMENT (docs/roster-v3.md): the card is taken, the world is still frozen: the drone's name is stamped on the
// screen (WorldBanner), a ring of sparks leaves the drone and the squad flashes. A fusion also opens a slot (the new drone flies in)
// and says it is saved to the ATLAS LOG, where the pair stays found for good (DroneDiscoveryStore).
public static class RosterMoments
{
    public const string EvolvedWord = "EVOLVED", FusedWord = "FUSION", SlotWord = "A NEW SLOT OPENS", LogWord = "SAVED TO THE ATLAS LOG";
    public const int Sparks = 10;

    public static string Banner(PickCard card)
    {
        string name = DroneTypes.Name(card.type);
        return card.kind == PickKind.Fusion ? FusedWord + ": " + name : EvolvedWord + ": " + name;
    }
    public static string SubLine(PickCard card) { return card.kind == PickKind.Fusion ? SlotWord + ". " + LogWord : DroneTypes.Line(card.type, 1); }

    public static void Play(PickCard card, DronePickDeck.Result r)
    {
        if (card.kind != PickKind.Combo && card.kind != PickKind.Fusion) return;
        WorldBanner.Show(Banner(card), 2.8f, card.kind == PickKind.Fusion ? WorldBanner.Style.Alarm : WorldBanner.Style.Classic,
                         card.kind == PickKind.Fusion ? TagPalette.Role.Reward : TagPalette.Role.Info);
        var battery = FloatieBattery.Current;
        if (battery == null || r.slot < 0) return;
        Vector3 at = battery.BodyAt(r.slot);
        Color c = DroneLooks.FamilyColour(card.type);
        for (int k = 0; k < Sparks; k++)
        {
            float a = k * Mathf.PI * 2f / Sparks;
            FloatieFx.Spark(FloatieFx.Kind.UpgradeMuzzle, at, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f), c);
        }
        if (card.kind == PickKind.Fusion) LimitBreakPulse.Kick(battery.gameObject);
    }
}
