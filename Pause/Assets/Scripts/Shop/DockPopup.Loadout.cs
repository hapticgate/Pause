using UnityEngine;
using UnityEngine.UI;

public partial class DockPopup
{
    RectTransform droneBadge;
    Text droneBadgeCount;
    public int StartingDronesShown { get; private set; }
    public bool DroneBadgeVisible => droneBadge != null && droneBadge.gameObject.activeSelf;
    void BuildDroneBadge()
    {
        droneBadge = Rect("StartingDrones", body);
        var icon = Rect("Drone", droneBadge);
        Place(icon, new Vector2(0f, .5f), Vector2.zero, Vector2.one * LivesIconSize, new Vector2(0f, .5f));
        var image = icon.gameObject.AddComponent<Image>(); image.sprite = DockLoadoutArt.Drone; image.preserveAspect = true; image.raycastTarget = false;
        droneBadgeCount = Label("Count", droneBadge, font, StatusSize, TextAnchor.MiddleLeft, AkiraPalette.Cyan);
        Place(droneBadgeCount.rectTransform, new Vector2(0f, .5f), new Vector2(LivesIconSize + 3f, 0f), new Vector2(14f, 18f), new Vector2(0f, .5f));
    }
    void ShowDrones(int ship)
    {
        ShowStarter(ship);
        StartingDronesShown = DroneSquad.StartingFor(ship);
        int level = ShipWeaponUpgrades.Level(ship);
        bool preview = SkinRowVisible && !ShipSkins.IsOwned(ship, SkinShown);
        int next = DroneSquad.UnlockedAtLevel(Mathf.Min(ShipWeaponUpgrades.MaxLevel, level + 1));
        droneBadgeCount.text = StartingDronesShown + ((preview && next > StartingDronesShown) || LimitDronePreviewed(ship) ? "+1" : "");
    }
    void FitDroneBadge(ref float x)
    {
        float width = LivesIconSize + 3f + droneBadgeCount.preferredWidth;
        Place(droneBadge, new Vector2(1f, 1f), new Vector2(-x, -Pad - 34f), new Vector2(width, 18f), new Vector2(1f, .5f));
        x += width + 8f;
    }

    // ---- the signature starter drone (DroneStarters): icon, name and one line, at the foot of the power preview, so a
    // player sees what the ship starts every run with before buying it. ----
    RectTransform starterRow;
    Image starterIcon;
    Text starterName, starterLine;
    public string StarterNameText { get { return starterName != null ? starterName.text : ""; } }
    public string StarterLineText { get { return starterLine != null ? starterLine.text : ""; } }
    public bool StarterRowVisible { get { return starterRow != null && starterRow.gameObject.activeInHierarchy; } }
    // the drone's picture (the v3 art, or the plain drone mark if a ship has none)
    public Sprite StarterIconShown { get { return starterIcon != null && starterIcon.enabled ? starterIcon.sprite : null; } }
    void BuildStarterRow()
    {
        float w = PanelWidth - 2f * Pad, h = StarterRowHeight;
        starterRow = Rect("Starter", previewRoot);
        Place(starterRow, new Vector2(.5f, 1f), new Vector2(0f, -StarterRowTop), new Vector2(w, h), new Vector2(.5f, 1f));
        var icon = Rect("Icon", starterRow);
        Place(icon, new Vector2(0f, .5f), Vector2.zero, new Vector2(h, h), new Vector2(0f, .5f));
        starterIcon = icon.gameObject.AddComponent<Image>(); starterIcon.preserveAspect = true; starterIcon.raycastTarget = false;
        // one line at the card's type floor (SmallSize - 1): the name in gold, the line after it
        starterName = Label("Name", starterRow, font, SmallSize - 1, TextAnchor.MiddleLeft, DockArt.Gold);
        starterName.fontStyle = FontStyle.Bold;
        starterLine = Label("Line", starterRow, font, SmallSize - 1, TextAnchor.MiddleLeft, AkiraPalette.Muted);
    }
    void ShowStarter(int ship)
    {
        if (starterRow == null) return;
        var shown = DroneStarters.Display(ship);   // what will really fly (drone_wave2 / dust level-ups off: the fallback)
        var sprite = shown.icon != null ? shown.icon : DockLoadoutArt.Drone;
        starterIcon.sprite = sprite; starterIcon.enabled = sprite != null;
        starterName.text = shown.name;
        starterLine.text = shown.line;
        float h = StarterRowHeight, x = h + 4f, nameW = Mathf.Ceil(starterName.preferredWidth) + 1f;
        Place(starterName.rectTransform, new Vector2(0f, .5f), new Vector2(x, 0f), new Vector2(nameW, h), new Vector2(0f, .5f));
        Place(starterLine.rectTransform, new Vector2(0f, .5f), new Vector2(x + nameW + 8f, 0f), new Vector2(PanelWidth - 2f * Pad - x - nameW - 8f, h), new Vector2(0f, .5f));
    }
}
