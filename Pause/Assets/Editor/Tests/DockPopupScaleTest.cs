using UnityEditor.SceneManagement;
using UnityEngine;

// The ship popup is drawn at 85% of its original size (DockPopup.PopupScale)
// with its touch targets kept finger-sized. Original sizes are pinned here
// (300 x 126 locked, 300 x 214 owned, canvas units, plus the power preview on
// top) so a drift shows up.
public static class DockPopupScaleTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DPS] PASS  " : "[DPS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    // Master before this change: the card in canvas units.
    const float OldWidth = 300f, OldLockedHeight = 126f + DockPopup.PreviewHeight, OldOwnedHeight = 224f + DockPopup.PreviewHeight;

    // The dock's attack preview plays what the flight draws (ShipFxArt.UltimateStrip, the one table of which strip each
    // part of an ultimate draws): every strip in a ship's plan is its own attack strip or one its ultimate uses, every
    // strip its ultimate uses is in the plan, and the reworked attacks keep their in-game order and art.
    static void PlansMatchTheFlight()
    {
        bool only = true, every = true;
        string bad = null;
        foreach (int ship in ShipId.All)
        {
            var attack = ShipLoadoutTable.For(ship).attack;
            var plan = PowerPreview.AttackPlan(ship);
            foreach (var p in plan.parts)
            {
                bool known = p.suffix == "attack";
                foreach (ShipFxArt.UltimatePart part in System.Enum.GetValues(typeof(ShipFxArt.UltimatePart)))
                    known |= p.suffix != null && p.suffix == ShipFxArt.UltimateStrip(attack, part);
                if (!known) { only = false; bad = ShipId.KeyOf(ship) + " plays " + p.suffix; }
            }
            foreach (ShipFxArt.UltimatePart part in System.Enum.GetValues(typeof(ShipFxArt.UltimatePart)))
            {
                string strip = ShipFxArt.UltimateStrip(attack, part);
                if (strip == null) continue;
                bool inPlan = false;
                foreach (var p in plan.parts) inPlan |= p.suffix == strip;
                if (!inPlan) { every = false; bad = ShipId.KeyOf(ship) + " lacks " + strip; }
            }
        }
        Check("every dock attack preview plays only strips its ultimate draws" + (!only ? " (" + bad + ")" : ""), only);
        Check("every strip an ultimate draws is in its dock preview" + (!every ? " (" + bad + ")" : ""), every);

        // Volt Viper: the chain is a VoltArcs line in play, so the preview is the spark, then the zaps (no main loop)
        var viper = PowerPreview.AttackPlan(2).parts;
        bool viperOk = viper.Length == 2 && viper[0].suffix == "attack_shot" && viper[0].first == 0 && viper[1].suffix == "attack" && viper[1].first == 8;
        Check("Volt Viper's preview: the spark homes in, then the zaps (not the main strip's old arc loop)", viperOk);

        // Gold Warden: the pod flies, then stands as its open turret (not the main strip's old unfold), then its bolt
        var cells = new Sprite[PowerPreview.Cells];
        bool filled = PowerPreview.Fill(7, false, cells);
        var warden = PowerPreview.AttackPlan(7).parts;
        bool noUnfold = true;
        foreach (var p in warden) noUnfold &= !(p.suffix == "attack" && p.first >= ShipFxArt.LoopFrames);
        Check("Gold Warden's preview: pod, open turret, bolt and its hit; never the old unfold cells",
              filled && noUnfold && warden.Length == 4 && warden[1].suffix == ShipFxArt.TurretStrip &&
              SentryTurret.Assembled != null && cells[ShipFxArt.LoopFrames] == SentryTurret.Assembled &&
              cells[ShipFxArt.LoopFrames + 1] == ShipFxArt.Extra(7, "attack_shot", 0) && cells[2 * ShipFxArt.LoopFrames + 1] == ShipFxArt.Extra(7, "attack_shot", 8));

        // Jade Phantom: the ring, the ice crust and its crack, THEN the shatter (as StepFrozen / Shatter play them)
        var nova = PowerPreview.AttackPlan(6).parts;
        bool novaOk = nova.Length == 4 && nova[0].suffix == "attack" && nova[0].first == 0 &&
                      nova[1].suffix == "attack_ice" && nova[1].first == 0 && nova[2].suffix == "attack_ice" && nova[2].first == 8 &&
                      nova[3].suffix == "attack" && nova[3].first == 8;
        Check("Jade Phantom's preview: ring, ice crust, crack, then the shatter", novaOk);
    }

    // The power preview: every ship has frames, names and lines for both
    // kinds; it alternates on a timer until tapped; the card fits the smallest phone.
    static void PreviewChecks(DockPopup popup, Transform anchor)
    {
        bool frames = true, text = true;
        var cells = new Sprite[PowerPreview.Cells];
        foreach (int ship in ShipId.All)
            foreach (bool power in new[] { false, true })
            {
                frames &= PowerPreview.Fill(ship, power, cells);
                text &= PowerPreview.Name(ship, power).Length > 0 && PowerPreview.Line(ship, power).Length > 0;
            }
        bool plans = true;
        foreach (int ship in ShipId.All)
            foreach (bool power in new[] { false, true })
            {
                bool all = PowerPreview.Fill(ship, power, cells);
                int n = PowerPreview.CellCount(ship, power);
                for (int i = 0; i < n; i++) all &= cells[i] != null;
                foreach (int c in PowerPreview.Sequence(ship, power)) all &= c < n;
                plans &= all && n >= 16 && n <= PowerPreview.Cells;
            }
        Check("every ship's dock preview plan finds all its cells (the nuke's shockwave and mushroom, the sentries' bolt, the nova's ice...)", plans);
        bool flightArt = true;
        foreach (int ship in ShipId.All)
        {
            string strip = ShipFxArt.PowerStripName(ShipLoadoutTable.For(ship).power);
            if (strip == null) continue;
            // a superseded generic strip stays deleted, and the preview never falls back to it
            flightArt &= ShipFxArt.Strip(ship, true) == null;
            var own = ShipFxArt.Strip(ship, strip);
            PowerPreview.Fill(ship, true, cells);
            flightArt &= own != null && cells[0] != null && cells[0].texture == own[0].texture;
        }
        Check("each power's dock preview plays the strip the flight draws (Turtle's shell dome, not its old hex strip)", flightArt);
        Check("Paragon's attack preview ends on the shockwave and mushroom", PowerPreview.CellCount(16, false) == 48);
        Check("every ship (" + ShipId.Count + ") resolves non-null attack and power preview frames", frames && ShipId.Count == shopingShips.RosterTotal - 1);
        bool fit = true;
        foreach (int ship in ShipId.All)
            foreach (bool power in new[] { false, true })
            {
                PowerPreview.Fill(ship, power, cells);
                var b = PowerPreview.VisibleBounds(ship, power, cells);
                Vector2 size, at;
                PowerPreview.Fit(ship, power, cells, 62f, 276f, out size, out at);
                fit &= b.width > 0f && b.height > 0f && size.x > 0f && size.x <= 8f * 56f + .01f && b.height * size.x <= 62f * .86f + .01f;
            }
        bool v3 = true;
        foreach (int ship in new[] { 3, 10, 11, 12, 13, 14 })
        {
            v3 &= PowerPreview.Fill(ship, false, cells);
            for (int i = 0; i < PowerPreview.CellCount(ship, false); i++) v3 &= cells[i] != null;
        }
        var eye = new Sprite[PowerPreview.Cells];
        PowerPreview.Fill(10, false, eye);
        v3 &= eye[ShipFxArt.LoopFrames] == ShipFxArt.Extra(10, "attack_mark", 0) && eye[2 * ShipFxArt.LoopFrames] == ShipFxArt.Extra(10, "attack_mark", 8);
        Check("the six v3 ships' dock previews find all their cells (Paranoid's eye, then its marks and their detonation)", v3);
        PlansMatchTheFlight();
        Check("Solar Fang's wave and Dove's gust rise through the frame",
              PowerPreview.Rises(3) && PowerPreview.Rises(14) && !PowerPreview.Rises(12) &&
              PowerPreview.RiseOffset(0, 62f) < 0f && PowerPreview.RiseOffset(16, 62f) > 0f);
        Check("every ship's preview art fits the panel (visible box <= 85% of its height, zoom <= 3x, the ion laser 8x)", fit);
        Check("every ship has a preview name and line for both kinds", text);
        foreach (bool power in new[] { false, true })
        {
            var seq = PowerPreview.Sequence(power);
            bool burst = false, loop = false;
            foreach (int c in seq) { loop |= c >= 0 && c < 8; burst |= c >= 8; }
            Check((power ? "power" : "ultimate") + " sequence plays loop then burst frames", loop && burst && seq[0] == 0);
        }

        popup.safeView = new Rect(-50f, -50f, 100f, 100f);
        popup.SetDensity(.0132f);
        popup.Show(4, anchor, .3f, false, false, 3200f, 0f);
        Check("preview starts on the ultimate with its name and line",
              !popup.PreviewShowsPower && popup.PreviewName == PowerPreview.Name(4, false) && popup.PreviewLine == PowerPreview.Line(4, false));
        Check("the card lists both weapons and the trigger at once",
              popup.AttackNameText == PowerPreview.Name(4, false) && popup.AttackLineText == PowerPreview.Line(4, false) &&
              popup.PowerNameText == PowerPreview.Name(4, true) && popup.PowerLineText == PowerPreview.Line(4, true) &&
              popup.TriggerText.EndsWith(ShipLoadoutTable.TriggerLine(ShipLoadoutTable.For(4)).ToUpperInvariant()));
        Check("preview shows a frame while up", popup.PreviewSprite != null);
        popup.TapPreviewChip(true);
        Check("tapping POWER switches to the power and stops auto-alternating",
              popup.PreviewShowsPower && !popup.PreviewAutoAlternates && popup.PreviewName == PowerPreview.Name(4, true));
        popup.Show(5, anchor, .3f, false, false, 3200f, 0f);
        Check("a card kept open on another ship restarts the preview", !popup.PreviewShowsPower && popup.PreviewAutoAlternates);

        // the smallest supported phone: 1080 x 1920 (9:16), 420 dpi -> ~411 x 731 dp
        float wpp = 5.6f / 411f;
        popup.safeView = new Rect(-2.8f, -3.2f, 5.6f, 6.4f);
        popup.SetDensity(wpp);
        popup.Show(2, anchor, .3f, true, false, 0f, 0f);
        popup.ShowSkins(2, 0, 0f);
        Check("the tallest card (owned + preview) fits the safe view of a short phone",
              popup.WorldRect.height + popup.TailLength <= popup.safeView.height + .001f && popup.WorldRect.width <= popup.safeView.width + .001f);
        // LOCK IN / LOCKED IN on that phone: whole, at the full type size, inside the button, and the card no taller.
        float ownedH = popup.CurrentHeight;
        int savedShip = PlayerPrefs.GetInt(ShipId.SelectedKey, ShipId.Starter);
        PlayerPrefs.SetInt(ShipId.SelectedKey, ShipId.Starter);
        popup.Show(2, anchor, .3f, true, false, 0f, 0f);
        popup.ShowSkins(2, 0, 0f);
        Check("owned, not locked in: the button reads LOCK IN",
              popup.CurrentMode == DockPopup.Mode.LockIn && popup.ButtonLabel.text == DockPopup.LockInText);
        LabelFits(popup, "LOCK IN");
        PlayerPrefs.SetString(ShipId.OwnedKey(2), "True");
        PlayerPrefs.SetInt(ShipId.SelectedKey, 2);
        popup.Show(2, anchor, .3f, true, true, 0f, 0f);
        popup.ShowSkins(2, 0, 0f);
        Check("locked in: the button reads LOCKED IN and the status line is empty (no EQUIPPED)",
              popup.CurrentMode == DockPopup.Mode.LockedIn && popup.ButtonLabel.text == DockPopup.LockedInText &&
              popup.StatusText == "");
        LabelFits(popup, "LOCKED IN");
        Check("LOCKED IN keeps the card's size", Mathf.Approximately(popup.CurrentHeight, ownedH) &&
              popup.WorldRect.height + popup.TailLength <= popup.safeView.height + .001f);
        PlayerPrefs.SetInt(ShipId.SelectedKey, savedShip);
        popup.Show(5, anchor, .3f, false, false, 3200f, 0f);
        Check("an unowned ship still reads BUY", popup.CurrentMode == DockPopup.Mode.Buy && popup.ButtonLabel.text == "BUY");
        LabelFits(popup, "BUY");
        popup.safeView = new Rect(-50f, -50f, 100f, 100f);
        popup.SetDensity(.0132f);
    }

    // The action label is drawn whole at its full size inside the button (SetButtonText shrinks only what overflows).
    static void LabelFits(DockPopup popup, string what)
    {
        var label = popup.ButtonLabel;
        float room = ((RectTransform)popup.ActionButton.transform).rect.width;
        Check(what + ": the label is at the full " + DockPopup.ButtonSize + " (" + label.fontSize + ") and fits the button (" +
              label.preferredWidth.ToString("F0") + " of " + room.ToString("F0") + " units)",
              label.fontSize == DockPopup.ButtonSize && label.preferredWidth <= room);
    }

    // Wide / Ultra (a desktop window): the card is docked to its pane and fit to it, no PopupScale shrink.
    static void WideChecks(DockPopup popup, Transform anchor)
    {
        popup.Docked = true;
        popup.FitPane = true;
        float unitWorld = .0055f;   // the desktop UI unit in world units: its touch floor is far below the fit
        foreach (var pane in new[] { new Rect(1f, -3.2f, 3.4f, 6.4f), new Rect(1.5f, -3.2f, 5.0f, 6.4f), new Rect(0f, -2f, 2.5f, 4f) })
        {
            popup.safeView = pane;
            popup.SetDensity(unitWorld);
            popup.Show(2, anchor, .3f, true, false, 0f, 0f);
            popup.ShowSkins(2, 0, 0f);
            float fit = Mathf.Min(pane.width / DockPopup.PanelWidth, pane.height / DockPopup.OwnedHeight);
            string tag = "wide pane " + pane.width.ToString("F1") + "x" + pane.height.ToString("F1") + ": ";
            Check(tag + "owned: unit = min(paneW / 300, paneH / OwnedHeight), no .85 shrink", Mathf.Approximately(popup.Unit, fit) && popup.Unit > unitWorld * DockPopup.PopupScale);
            Check(tag + "owned card fits the pane and fills one of its axes",
                  popup.WorldRect.width <= pane.width + .001f && popup.WorldRect.height <= pane.height + .001f &&
                  (Mathf.Approximately(popup.WorldRect.width, pane.width) || Mathf.Approximately(popup.WorldRect.height, pane.height)));
            Check(tag + "docked at its pane's centre (no Follow float over the ship)",
                  Vector2.Distance(popup.WorldRect.center, pane.center) < .001f && !popup.Flipped);
            popup.Show(5, anchor, .3f, false, false, 3200f, 0f);
            float lockedFit = Mathf.Min(pane.width / DockPopup.PanelWidth, pane.height / DockPopup.BaseHeight);
            Check(tag + "locked: the card re-fits the pane (unit = min(paneW / 300, paneH / BaseHeight)) and fills it",
                  Mathf.Approximately(popup.Unit, lockedFit) &&
                  (Mathf.Approximately(popup.WorldRect.width, pane.width) || Mathf.Approximately(popup.WorldRect.height, pane.height)));
            Check(tag + "locked card is at least 80% of the pane's height unless the pane's width limits it", popup.WorldRect.height >= .8f * pane.height || Mathf.Approximately(popup.WorldRect.width, pane.width));
            float unitPt = popup.Unit / unitWorld;
            Check(tag + "touch floor kept: HitUnits drawn >= 48 desktop units", DockPopup.HitUnits * unitPt >= 47.9f);
        }
        popup.Docked = false;
        popup.FitPane = false;
        popup.safeView = new Rect(-50f, -50f, 100f, 100f);
        popup.SetDensity(.0132f);
        popup.Show(5, anchor, .3f, false, false, 3200f, 0f);
        Check("phone path after wide: back to 0.85 x wpp", Mathf.Approximately(popup.Unit, .0132f * DockPopup.PopupScale));
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var anchor = new GameObject("~Anchor").transform;
        var popup = DockPopup.Create(null, font, null);
        popup.safeView = new Rect(-50f, -50f, 100f, 100f);   // roomy: no fit-shrink
        Check("the one scale constant is 0.85", Mathf.Approximately(DockPopup.PopupScale, .85f));
        Check("layout constants are the originals (width 300, locked 126, owned 224: the weapon row is two lines tall)",
              DockPopup.PanelWidth == OldWidth && DockPopup.BaseHeight == OldLockedHeight && DockPopup.OwnedHeight == OldOwnedHeight);
        Check("the preview is 156 units tall (the clip frame beside the tabs and the shown tab's text, then the starter drone line)", DockPopup.PreviewHeight == 156f && DockPopup.StarterRowTop == 137f);
        PreviewChecks(popup, anchor);
        PlayerPrefs.SetString(ShipId.OwnedKey(2), "True");
        foreach (float wpp in new[] { .0066f, .0092f, .0132f, .0200f })   // world units per point: small to large phones
        {
            popup.SetDensity(wpp);
            popup.Show(5, anchor, .3f, false, false, 3200f, 0f);
            float w = popup.WorldWidth, h = popup.CurrentHeight;
            Check("wpp " + wpp + ": locked card is 0.85 x old (" + w.ToString("F3") + " x " + h.ToString("F3") + ")",
                  Mathf.Approximately(w, OldWidth * wpp * .85f) && Mathf.Approximately(h, OldLockedHeight * wpp * .85f));
            popup.Show(2, anchor, .3f, true, false, 0f, 0f);
            popup.ShowSkins(2, 0, 0f);
            Check("wpp " + wpp + ": owned card is 0.85 x old",
                  Mathf.Approximately(popup.WorldWidth, OldWidth * wpp * .85f) && Mathf.Approximately(popup.CurrentHeight, OldOwnedHeight * wpp * .85f));

            // touch targets in points: >= 48
            float unitPt = popup.Unit / wpp;
            var action = (RectTransform)popup.ActionButton.transform;
            float pad = popup.ActionButton.targetGraphic.raycastPadding.y;
            float actionH = (action.rect.height - pad - popup.ActionButton.targetGraphic.raycastPadding.w) * unitPt;
            Check("wpp " + wpp + ": action hit height " + actionH.ToString("F1") + " pt >= 48", actionH >= 47.9f);
            var closeG = popup.CloseButton.targetGraphic;
            float closeH = (((RectTransform)closeG.transform).rect.height - closeG.raycastPadding.y - closeG.raycastPadding.w) * unitPt;
            Check("wpp " + wpp + ": close hit " + closeH.ToString("F1") + " pt >= 48", closeH >= 47.9f);
            bool sw = true;
            foreach (var s in popup.swatches)
            {
                var r = s.hit.rectTransform.rect;
                sw &= r.width * unitPt >= 47.9f && r.height * unitPt >= 47.9f;
            }
            Check("wpp " + wpp + ": every swatch slot >= 48 x 48 pt", sw);
        }
        WideChecks(popup, anchor);
        Object.DestroyImmediate(popup.gameObject);
        Object.DestroyImmediate(anchor.gameObject);
        Debug.Log("[DPS] failures: " + fails);
        return fails;
    }
}
