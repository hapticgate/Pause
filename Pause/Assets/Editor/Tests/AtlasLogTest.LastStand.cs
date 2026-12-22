using UnityEngine;

// AtlasLogTest: the LAST STAND card shows the hull (and colour) of the ship the saved run flew, every time the record
// changes -- not the first one it ever drew, not whatever is equipped now.
public static partial class AtlasLogTest
{
    static AtlasLogEntry LastStandEntry()
    {
        foreach (var e in AtlasLogCatalogue.All) if (e.id == KillCamArchive.AtlasLogId) return e;
        return null;
    }

    static void CheckLastStandIcon()
    {
        var entry = LastStandEntry();
        Check("last stand icon: the catalogue lists the entry, live", entry != null && entry.live);
        if (entry == null) return;

        string keepRecord = PlayerPrefs.GetString(KillCamArchive.PrefsKey, "");
        int keepShip = PlayerPrefs.GetInt(ShipId.SelectedKey, ShipId.Starter);
        try
        {
            int neon = ShipId.FromKey("NeonComet"), paragon = ShipId.FromKey("Paragon"), warden = ShipId.FromKey("GoldWarden");
            Check("last stand icon: ships resolve", neon > 0 && paragon > 0 && warden > 0);

            // Several last stands one after the other, all read through the one entry (and its animation) as the live game does.
            // The equipped ship stays Neon Comet throughout: the card follows the record, not the dock.
            ShipId.Equip(neon);
            var cases = new[] { new[] { neon, 0 }, new[] { paragon, 0 }, new[] { warden, 2 }, new[] { paragon, ShipSkins.Special }, new[] { neon, 1 } };
            Sprite previous = null;
            foreach (var c in cases)
            {
                var record = new KillCamArchive.Record { score = 100, utcTicks = 1, ship = c[0], skin = c[1], world = "Space", killer = "" };
                PlayerPrefs.SetString(KillCamArchive.PrefsKey, record.Format());
                var want = ShipHullArt.Get(c[0], c[1], 0, 0);
                var got = AtlasLogCatalogue.LastStandArt();
                string tag = "last stand icon: " + ShipId.KeyOf(c[0]) + " skin " + c[1];
                Check(tag + " resolves its own intact hull", want != null && got == want);
                Check(tag + " the entry follows the record", entry.Sprite == want);
                var anim = AtlasLogAnimations.For(entry);
                Check(tag + " the card's animation follows the record", anim != null && anim.HasArt && anim.idle[0] == want);
                Check(tag + " differs from the one before", previous == null || previous != want);
                previous = want;
            }

            // After a restart: nothing but PlayerPrefs is left, and the record parses back to the same ship and colour.
            var parsed = KillCamArchive.Record.Parse(PlayerPrefs.GetString(KillCamArchive.PrefsKey));
            Check("last stand icon: the record round-trips ship and colour", parsed != null && parsed.ship == neon && parsed.skin == 1);

            // No record: the equipped ship in its own colour.
            PlayerPrefs.DeleteKey(KillCamArchive.PrefsKey);
            int eq = ShipId.Equipped();
            Check("last stand icon: no record shows the equipped ship", entry.Sprite == ShipHullArt.Get(eq, ShipSkins.Equipped(eq), 0, 0));
        }
        finally
        {
            if (string.IsNullOrEmpty(keepRecord)) PlayerPrefs.DeleteKey(KillCamArchive.PrefsKey);
            else PlayerPrefs.SetString(KillCamArchive.PrefsKey, keepRecord);
            PlayerPrefs.SetInt(ShipId.SelectedKey, keepShip);
        }
    }
}
