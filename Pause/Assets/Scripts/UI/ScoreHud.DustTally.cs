using UnityEngine;
using UnityEngine.UI;

// The caught star dust's running "+N" over the ship (DustTally): one Text of the popups' own make (the HUD font, bold,
// the ink outline), in the dust's amber. It sits DustTallyLift canvas units over the ship and follows it while the total
// is live; each catch re-sets the figure and punches it (stepped: big for a drawing, a squash, settled), a fresh total pops
// in from nothing. Once it goes quiet it rises DustTallyRise and fades in steps. On the popups' clock (StepPopups), so it
// freezes with the world and clears on death.
public partial class ScoreHud
{
    public const string DustTallyName = "DustTally";
    public const int DustTallySize = 26;          // (a PrewarmSizes size: its glyphs are ready)
    public const float DustTallyLift = 70f;       // canvas units over the ship
    public const float DustTallyRise = 34f;       // its rise as it fades
    public const float DustTallyPunch = 1.35f, DustTallyPop = 1.6f;
    public static readonly Color DustTallyColour = AkiraPalette.Amber;   // the dust's own highlight (dustbit / dustsm: #FFB43C)

    Text dustTally;
    DustTally.Run dustRun = DustTally.NewRun();
    float dustPunchAge = -1f;
    bool dustFresh;
    Vector3 dustShip;

    public Text DustTallyText => dustTally;
    public DustTally.Run DustTallyRun => dustRun;
    public bool DustTallyShowing => dustTally != null && dustTally.gameObject.activeSelf;

    void BuildDustTally()
    {
        if (dustTally != null || canvasRect == null) return;
        var go = new GameObject(DustTallyName, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(canvasRect, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        rt.sizeDelta = new Vector2(240f, 48f);
        dustTally = go.GetComponent<Text>();
        Style(dustTally, font, DustTallySize, DustTallyColour, TextAnchor.MiddleCenter);
        dustTally.text = "";
        go.SetActive(false);
        DustTally.Prewarm();
    }

    void OnDustCaught(int quarters, Vector3 ship) { ShowDustCatch(quarters, ship); }

    // A piece worth `quarters` was caught by the ship at `ship` (public: tests and stills drive it).
    public Text ShowDustCatch(int quarters, Vector3 ship)
    {
        if (canvasRect == null || quarters <= 0) return null;
        if (popups == null) BuildPopups();
        BuildDustTally();
        dustFresh = dustRun.Add(quarters);
        dustShip = ship;
        dustPunchAge = 0f;
        dustTally.text = DustTally.Format(dustRun.Quarters);
        var c = DustTallyColour; c.a = 1f; dustTally.color = c;
        if (!dustTally.gameObject.activeSelf) dustTally.gameObject.SetActive(true);
        dustTally.transform.SetAsLastSibling();
        PlaceDustTally();
        return dustTally;
    }

    void StepDustTally(float dt)
    {
        if (dustTally == null || !dustTally.gameObject.activeSelf) return;
        dustRun.Step(dt);
        if (!dustRun.Showing) { dustTally.gameObject.SetActive(false); dustPunchAge = -1f; return; }
        if (dt > 0f && dustPunchAge >= 0f) dustPunchAge += dt;
        // it follows the ship while the total is live (and the world runs: a frozen world holds it still)
        if (dustRun.Live && dt > 0f)
        {
            var ship = EliteSystem.Player;
            if (ship != null) dustShip = ship.position;
        }
        PlaceDustTally();
    }

    void PlaceDustTally()
    {
        float scale = PopupScale();
        dustTally.fontSize = PopupSize(DustTallySize);
        float rise = DustTallyRise * scale;
        // held on twos (12 drawings a second), like the other popups
        float f = Mathf.Floor(dustRun.Fade01 * DustTally.FadeSeconds * 12f) / (DustTally.FadeSeconds * 12f);
        Vector2 at = ToCanvas(dustShip) + new Vector2(0f, DustTallyLift * scale);
        at = KeepInSafeArea(dustTally, at, rise);
        at.y += rise * (1f - (1f - f) * (1f - f));
        var rt = dustTally.rectTransform;
        rt.anchoredPosition = new Vector2(Mathf.Round(at.x), Mathf.Round(at.y));   // whole units: crisp
        float t = dustPunchAge < 0f ? 99f : Mathf.Floor(dustPunchAge * 12f);
        float s = t < 1f ? (dustFresh ? DustTallyPop : DustTallyPunch) : t < 2f ? .92f : 1f;
        if (!Mathf.Approximately(rt.localScale.x, s)) rt.localScale = new Vector3(s, s, 1f);
        var c = dustTally.color;
        float a = dustRun.Alpha;
        if (!Mathf.Approximately(c.a, a)) { c.a = a; dustTally.color = c; }
    }
}
