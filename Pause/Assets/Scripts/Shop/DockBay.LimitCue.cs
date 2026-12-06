using UnityEngine;

// The berth's "LIMIT BREAK available" cue (LimitBreakCue.ShowsFor): an electric dashed frame just outside the bay (under the
// ship, turned with the bay) that marches and breathes, and a small LIMIT BREAK pill on the bay's lane edge (the nose end of a
// row bay, the top edge of a lane bay), upright like every label. It lives on its own child with its own small Update
// (DockLimitCueBlink), active only while the cue shows, so the berth itself can still switch off when idle.
public partial class DockBay
{
    Transform cueRoot, cuePill;
    SpriteRenderer cueFrame, cuePlate, cueRing;
    TextMesh cueText;
    DockLimitCueBlink cueBlink;

    public const float CuePillH = .2f;          // world units (about 17 kit px)
    public const float CueTextH = .1f;
    public bool ShowsLimitCue => cueRoot != null && cueRoot.gameObject.activeSelf;
    public string LimitCueText => cueText != null ? cueText.text : "";
    public SpriteRenderer LimitCueFrame => cueFrame;
    public DockLimitCueBlink LimitCueBlink => cueBlink;
    public float CuePillWidth { get; private set; }

    void BuildLimitCue(Font font)
    {
        var rootGo = new GameObject("LimitCue");
        cueRoot = rootGo.transform;
        cueRoot.SetParent(transform, false);
        // the frame turns with the bay (Orient); the pill stays upright (bay root)
        cueFrame = MakeSprite("LimitFrame", LimitBreakCue.Frame(0), Vector3.zero, OrderHighlight, orient);
        cueFrame.color = ShipLimitBreak.Electric;
        cuePill = new GameObject("LimitPill").transform;
        cuePill.SetParent(cueRoot, false);
        // the electric keyline: a crisp solid rect just bigger than the plate (the kit chip's gold rim would tint olive)
        cueRing = MakeSprite("Ring", LimitBreakCue.White, Vector3.zero, OrderLabel + 2, cuePill);
        cueRing.color = ShipLimitBreak.Electric;
        cuePlate = MakeSprite("Plate", DockArt.Get("chip", 6f), Vector3.zero, OrderLabel + 3, cuePill);
        cuePlate.drawMode = SpriteDrawMode.Sliced;
        cuePlate.color = new Color(.04f, .07f, .13f, .96f);
        cueText = MakeText("LimitText", font, Vector3.zero, CueTextH, TextAnchor.MiddleCenter);
        cueText.transform.SetParent(cuePill, false);
        cueText.transform.localPosition = new Vector3(0f, -.004f, 0f);
        cueText.text = LimitBreakCue.PillText;
        cueText.fontStyle = FontStyle.Bold;
        cueText.color = ShipLimitBreak.ElectricCore;
        cueText.GetComponent<MeshRenderer>().sortingOrder = OrderLabel + 4;
        // (the label's width: the same estimate the price tag uses, a little tighter for the smaller type)
        CuePillWidth = .16f + LimitBreakCue.PillText.Length * .062f;
        cuePlate.size = new Vector2(CuePillWidth, CuePillH);
        cueRing.transform.localScale = new Vector3(CuePillWidth + .03f, CuePillH + .03f, 1f);
        cueBlink = rootGo.AddComponent<DockLimitCueBlink>();
        cueBlink.Bind(cueFrame, cueRing, cueText);
        rootGo.SetActive(false);
        cueFrame.gameObject.SetActive(false);
    }

    // Shows or hides the cue for this berth's ship (RefreshStatus); never on a launching ship.
    void RefreshLimitCue()
    {
        if (cueRoot == null) return;
        bool on = Owned && !Launching && LimitBreakCue.ShowsFor(index);
        if (cueRoot.gameObject.activeSelf != on) cueRoot.gameObject.SetActive(on);
        if (cueFrame.gameObject.activeSelf != on) cueFrame.gameObject.SetActive(on);
        if (on) { PlaceLimitCue(); cueBlink.Step(Time.unscaledTime + phase); }
    }

    // The launching hull has left its bay: the cue goes with the selection light.
    void HideLimitCue()
    {
        if (cueRoot == null) return;
        cueRoot.gameObject.SetActive(false);
        cueFrame.gameObject.SetActive(false);
    }

    // The pill straddles the bay's lane edge: the nose end of a row bay (the lane between two facing rows), the top edge of a
    // lane bay (the gap between two bays). Never on the service wall, where the number, the status icon and the loadout sit.
    void PlaceLimitCue()
    {
        if (cuePill == null) return;
        float px = DockLayout.Px;
        cuePill.localPosition = Side ? new Vector3(0f, 48f * px, 0f) : new Vector3(0f, nose.y * 64f * px, 0f);
    }

    // The pill's rectangle (bay-root space), for the layout tests.
    public Rect LimitCuePillRect
    {
        get
        {
            if (!ShowsLimitCue) return new Rect(0f, 0f, 0f, 0f);
            Vector3 c = cuePill.localPosition;
            return new Rect(c.x - CuePillWidth * .5f, c.y - CuePillH * .5f, CuePillWidth, CuePillH);
        }
    }
}
