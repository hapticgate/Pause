using UnityEngine;
using UnityEngine.UI;

// The SHADOW of the upgrade an offer card is about (UpgradeOfferCard, both kinds; DustOfferCard): the ship in the
// upgrade's colour parked in a dock berth exactly the way ShipOfferCard parks an unbought ship -- the hull drawn
// through the dock's own ship material (DockArt.ShipMaterial) at _Silhouette 1 in DockBay.SilhouetteInk, so only the
// shape shows until it is bought. A step that is not a colour (a limit-break step: DustOffer.NextUpgradeBadge) shows the
// ship's current hull with a badge ("+1 HEART", "+1 DRONE").
//
// Paint(ink, flash, alpha) is the same paint as ShipOfferCard's: the cards run its reveal (ShipOfferRules.RevealInk /
// RevealFlash) on BUY. Where the dock shader is unsupported a flat ink tint stands in, as in DockBay.
public sealed class OfferShipShadow : MonoBehaviour
{
    public const string RootName = "ShipShadow";
    static int silhouetteId, inkId, flashId, saturationId;

    Image hull;
    Material hullMaterial;
    float ink = 1f, flash;

    public Image Hull { get { return hull; } }
    public Image Berth { get; private set; }
    public Text Badge { get; private set; }
    public int ShipIndex { get; private set; }
    public int Skin { get; private set; }
    public float InkAmount { get { return ink; } }
    public float FlashAmount { get { return flash; } }
    public bool UsesDockMaterial { get { return hullMaterial != null; } }
    // A shadow: fully inked (nothing of the colours shows yet).
    public bool IsShadow { get { return ink >= 1f; } }

    // Builds the berth + hull centred at `center` (panel units) under `panel`. `badge` (may be null) sits on the berth.
    public static OfferShipShadow Build(RectTransform panel, Font font, int ship, int skin, Vector2 center,
                                        float berthW, float berthH, float hullSize, string badge)
    {
        var go = new GameObject(RootName, typeof(RectTransform));
        go.transform.SetParent(panel, false);
        var rt = (RectTransform)go.transform;
        UpgradeOfferCard.Place(rt, UpgradeOfferCard.Centered(center.x, center.y, berthW, berthH));
        var shadow = go.AddComponent<OfferShipShadow>();
        shadow.ShipIndex = ship;
        shadow.Skin = skin;

        shadow.Berth = UpgradeOfferCard.NewImage("Berth", rt, DockArt.Get("bay"), Color.white);
        shadow.Berth.preserveAspect = true;
        UpgradeOfferCard.Stretch(shadow.Berth.rectTransform);

        var sprite = ShipHullArt.Get(ship, ShipSkins.Has(ship, skin) ? skin : ShipSkins.Stock, 0, 0);
        shadow.hull = UpgradeOfferCard.NewImage("Hull", rt, sprite, Color.white);
        shadow.hull.preserveAspect = true;
        shadow.hull.enabled = sprite != null;   // never a flat ink square
        // centred on the berth's inner frame (its art sits a little above the middle; ShipOfferCard: +11 of 252)
        UpgradeOfferCard.Place(shadow.hull.rectTransform, UpgradeOfferCard.Centered(0f, berthH * 11f / 252f, hullSize, hullSize));

        var shared = DockArt.ShipMaterial;
        if (shared != null)
        {
            if (silhouetteId == 0)
            {
                silhouetteId = Shader.PropertyToID("_Silhouette");
                inkId = Shader.PropertyToID("_Ink");
                flashId = Shader.PropertyToID("_Flash");
                saturationId = Shader.PropertyToID("_Saturation");
            }
            shadow.hullMaterial = new Material(shared) { name = "OfferShadowHull", hideFlags = HideFlags.DontSave };
            shadow.hullMaterial.SetFloat(saturationId, 1f);
            shadow.hull.material = shadow.hullMaterial;
        }

        if (!string.IsNullOrEmpty(badge))
        {
            var b = new GameObject("Badge", typeof(RectTransform), typeof(Text));
            b.transform.SetParent(rt, false);
            var t = b.GetComponent<Text>();
            t.font = font;
            t.text = badge;
            t.fontSize = 22;
            t.fontStyle = FontStyle.Bold;
            t.color = DockArt.Gold;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            UpgradeOfferCard.Place(t.rectTransform, UpgradeOfferCard.Centered(0f, -berthH * .5f + 18f, berthW, 28f));
            UpgradeOfferCard.Outline(b, AkiraPalette.Ink, 2f);
            shadow.Badge = t;
        }
        shadow.Paint(1f);
        return shadow;
    }

    public void Paint(float inkAmount, float flashAmount = 0f, float alpha = 1f)
    {
        ink = Mathf.Clamp01(inkAmount);
        flash = flashAmount;
        if (hull == null) return;
        if (hullMaterial != null)
        {
            // The dock shader ignores the vertex alpha at full ink, so a card's fade reaches the silhouette through the
            // ink's alpha (as ShipOfferCard).
            Color c = DockBay.SilhouetteInk;
            c.a *= alpha;
            hullMaterial.SetFloat(silhouetteId, ink);
            hullMaterial.SetColor(inkId, c);
            hullMaterial.SetFloat(flashId, flash);
            hull.color = Color.white;
        }
        else
        {
            Color c = Color.Lerp(Color.white, DockBay.SilhouetteInk, ink);
            c = Color.Lerp(c, Color.white, flash);
            hull.color = c;
        }
    }

    // ShipOfferCard's reveal at `elapsed` seconds after BUY. True once it (and its hold) is over.
    public bool StepReveal(float elapsed)
    {
        float t = elapsed / ShipOfferRules.RevealSeconds;
        Paint(ShipOfferRules.RevealInk(t), ShipOfferRules.RevealFlash(t));
        return elapsed >= ShipOfferRules.RevealSeconds + ShipOfferRules.RevealHoldSeconds;
    }

    void OnDestroy()
    {
        if (hullMaterial == null) return;
        if (Application.isPlaying) Destroy(hullMaterial);
        else DestroyImmediate(hullMaterial);
        hullMaterial = null;
    }
}
