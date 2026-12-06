using UnityEngine;

// The one-time "NEW: LIMIT BREAK" callout (LimitBreakCue.TryCallout): a small opaque bubble in the dock, right beside the berth
// that shows the cue (above it, or below it when the lot's top edge is too close), in the break's electric line. It is drawn in
// world space over the lot and its bands (it never takes a touch: SpaceDock hit-tests the bays), follows the berth while the lot
// scrolls, breathes like the cue, and goes away when the player taps a ship, launches, or after Lifetime seconds.
public sealed class DockLimitCallout : MonoBehaviour
{
    public const float Lifetime = 8f;
    public const float W = 1.7f, H = .52f, Gap = .16f;   // bay units (a bay is 1.125 x 1.5); the gap clears the berth's LIMIT BREAK pill
    public const int Order = 36;                           // over the lot's header / footer bands (30-32), under a launching ship (40)

    SpriteRenderer ring, plate;
    TextMesh heading, line;
    SpaceDock dock;
    int ship;
    float shownAt = -1f;

    public bool Showing => gameObject.activeSelf && ship > 0;
    public int Ship => ship;
    public string HeadingText => heading != null ? heading.text : "";
    public string LineText => line != null ? line.text : "";
    public Rect WorldRect { get; private set; }

    public static DockLimitCallout Create(SpaceDock owner, Font font)
    {
        var go = new GameObject("~LimitCallout");
        go.transform.SetParent(owner.transform, false);
        var c = go.AddComponent<DockLimitCallout>();
        c.dock = owner;
        c.Build(font);
        go.SetActive(false);
        return c;
    }

    void Build(Font font)
    {
        // the electric keyline: a crisp solid rect just bigger than the plate (the kit chip's own gold rim would tint olive)
        ring = Sprite("Ring", Order);
        ring.sprite = LimitBreakCue.White;
        ring.drawMode = SpriteDrawMode.Simple;
        ring.transform.localScale = new Vector3(W + .05f, H + .05f, 1f);
        ring.color = ShipLimitBreak.Electric;
        plate = Sprite("Plate", Order + 1);
        plate.size = new Vector2(W, H);
        plate.color = new Color(.04f, .07f, .13f, 1f);
        heading = Text("Heading", font, .14f, new Vector3(0f, .1f, 0f), ShipLimitBreak.ElectricCore);
        heading.fontStyle = FontStyle.Bold;
        heading.text = LimitBreakCue.CalloutHeading;
        line = Text("Line", font, .088f, new Vector3(0f, -.115f, 0f), AkiraPalette.Bone);
        line.text = LimitBreakCue.CalloutText;
    }

    SpriteRenderer Sprite(string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = DockArt.Get("chip", 6f);
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.sortingOrder = order;
        return sr;
    }

    TextMesh Text(string name, Font font, float height, Vector3 at, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = at;
        var t = go.AddComponent<TextMesh>();
        t.font = font;
        t.fontSize = 64;
        t.characterSize = height * 10f / 64f;
        t.anchor = TextAnchor.MiddleCenter;
        t.alignment = TextAlignment.Center;
        t.color = color;
        var r = go.GetComponent<MeshRenderer>();
        if (font != null) r.sharedMaterial = font.material;
        r.sortingOrder = Order + 2;
        return t;
    }

    // Points the callout at ship `id`'s berth.
    public void Show(int id)
    {
        ship = id;
        shownAt = Time.unscaledTime;
        gameObject.SetActive(true);
        Place();
        Step(shownAt);
    }

    public void Hide()
    {
        ship = 0;
        shownAt = -1f;
        if (gameObject.activeSelf) gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        float now = Time.unscaledTime;
        if (ship <= 0 || dock == null || dock.Launching || now - shownAt > Lifetime) { Hide(); return; }
        Place();
        Step(now);
    }

    public void Step(float now)
    {
        Color c = ShipLimitBreak.Electric; c.a = LimitBreakCue.Breath(now);
        ring.color = c;
    }

    // Above the berth when it fits under the lot's top edge, else below it; kept inside the lot's viewport sideways. Sized with
    // the berths (the lot's scale).
    public void Place()
    {
        if (dock == null || ship <= 0 || dock.bays == null || ship >= dock.bays.Length || dock.bays[ship] == null) return;
        float k = Mathf.Max(.01f, dock.bays[ship].transform.lossyScale.x);
        transform.localScale = new Vector3(k, k, 1f);
        Rect bay = dock.BayWorldRect(ship), view = dock.ViewportWorldRect;
        float w = W * k, h = H * k, gap = Gap * k;
        float y = bay.yMax + gap + h * .5f;
        if (y + h * .5f > view.yMax) y = bay.yMin - gap - h * .5f;
        y = Mathf.Clamp(y, view.yMin + h * .5f, Mathf.Max(view.yMin + h * .5f, view.yMax - h * .5f));   // (a berth scrolled away)
        float x = Mathf.Clamp(bay.center.x, view.xMin + w * .5f, Mathf.Max(view.xMin + w * .5f, view.xMax - w * .5f));
        transform.position = new Vector3(x, y, transform.position.z);
        WorldRect = new Rect(x - w * .5f, y - h * .5f, w, h);
    }
}
