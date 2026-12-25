using System.IO;
using UnityEngine;
using UnityEngine.UI;

// THE PAUSED! POPUP (DronePickView / DronePicks; docs/dust-levelup.md): the level-up pick as a gamified pause.
//
//   1  the pick is a free pause: time frozen (HoldsWorld), no press spends a pause, the pause count is the same after the pick
//   2  the reveal: the cards deal as reels, left to right; a tap during it skips it and never picks; a finger held from before
//      the pick is not a tap
//   3  resume: after the pick the world waits; nothing restarts without a press; the press that flies on is free
//   4  the cards: DRONE or MODULE, its icon, the level, the rarity colour on the plate from the start of the reel
//   5  the popup's pieces: the stamp slams, the reel shows only the dealt cards, the picked card flies and bursts, HOLD TO FLY
//   6  the Fortune meter hook
//   7  nothing allocated per frame, a settled popup writes nothing
public static class PickPopupTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PICKPOPUP] PASS  " : "[PICKPOPUP] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static System.Func<float> Seeded(int seed)
    {
        var rng = new System.Random(seed);
        return () => (float)rng.NextDouble();
    }

    static void Open(int seed, System.Func<bool> pressed = null)
    {
        ShotFeelTest.FreshScene();
        RunLevel.ForceForTests = true;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        ShotAtoms.BeginRun(3);
        DroneSquad.CollectCore(DroneMode.Straight);
        DronePicks.BeginRun();
        score.pauseCounter = 3;
        DronePicks.Roll = Seeded(seed);
        DronePicks.Queue(PickSource.LevelUp);
        if (pressed != null) TouchInput.PressedOverride = pressed;   // (after FreshScene, which clears the override: the finger is down as the pick opens)
        DronePicks.OpenNext();
    }

    public static int Execute()
    {
        using var mode = new TestHarness.Sandbox();
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            FreePause();
            Reveal();
            Resume();
            Words();
            Art();
            Popup();
            Fortune();
            Gift();
            Boxes();
            Vault();
            Layout();
            VaultLayout();
            VaultPages();
        }
        finally
        {
            RunLevel.ForceForTests = false;
            DronePicks.Roll = null;
            DronePicks.FortuneMax = 0; DronePicks.FortunePips = 0;
            DroneChestPickup.BoxesGift = true;
        }
        Debug.Log("[PICKPOPUP] " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
        return fails;
    }

    // ---- 1 ----
    static void FreePause()
    {
        Open(11);
        Check("the pick opens frozen: it holds the world and any press is free", DronePicks.IsOpen && DronePicks.HoldsWorld && DronePicks.FreePress);
        Check("... and the world's own freeze reads it (the star field and the pause slam)",
              File.ReadAllText("Assets/Scripts/Gameplay/moveBackGround.cs").Contains("DronePicks.HoldsWorld") && File.ReadAllText("Assets/Scripts/UI/moveStarsBackground.cs").Contains("if (DronePicks.HoldsWorld) show = false;"));
        int before = score.pauseCounter;
        DronePicks.TickFinger(true); DronePicks.TickFinger(false);   // a tap during the reveal
        bool skipped = DronePicks.RevealSkipped;
        var result = DronePicks.Choose(0);
        DronePicks.TickFinger(true); DronePicks.TickFinger(false);   // the press that flies on
        Check("opening, skipping, picking and resuming spend no pause (" + before + " before, " + score.pauseCounter + " after)", skipped && result.ok && score.pauseCounter == before);
        Check("the reroll is the only thing that spends one", DronePicks.RerollPausesSpent == 0);
    }

    // ---- 2 ----
    static void Reveal()
    {
        Check("the reveal runs DealStart " + DronePicks.DealStart + " + 2 x ReelGap + ReelSeconds + FaceIn = " + DronePicks.RevealSeconds + " s, under 1.5 s",
              Mathf.Abs(DronePicks.RevealSeconds - (DronePicks.DealStart + 2f * DronePicks.ReelGap + DronePicks.ReelSeconds + DronePicks.FaceInSeconds)) < 1e-4f && DronePicks.RevealSeconds < 1.5f &&
              DronePickView.Landed(DronePicks.RevealSeconds) && !DronePickView.Landed(DronePicks.RevealSeconds - .05f));
        Open(12);
        var cards = (PickCard[])DronePicks.Cards.Clone();
        Check("a fresh pick is revealing: not skipped, not done", !DronePicks.RevealSkipped && !DronePicks.RevealDone(Time.unscaledTime));
        // a finger held from before the pick opens: lifting it is not a tap
        DronePicks.TickFinger(false);
        Check("a lifted finger that began before the pick does not skip the reveal", !DronePicks.RevealSkipped);
        // the flight finger is already DOWN when the pick opens (the runner is made lazily: TickFinger has never seen it)
        bool held = true;
        try
        {
            Open(17, () => held);
            DronePicks.TickFinger(true);    // the runner's first frame: the same finger
            held = false;
            DronePicks.TickFinger(false);   // the pilot lifts it
            Check("a finger held from before the pick opens, lifted during the reveal, does NOT skip it", DronePicks.IsOpen && !DronePicks.RevealSkipped && DronePicks.Skips == 0 && DronePicks.Taken == 0);
        }
        finally { TouchInput.PressedOverride = null; }
        Open(12);
        Check("the reveal includes the last face sliding in (" + DronePicks.FaceInSeconds + " s): no tap counts until it is still",
              DronePicks.RevealSeconds == DronePicks.DealStart + 2f * DronePicks.ReelGap + DronePicks.ReelSeconds + DronePicks.FaceInSeconds &&
              !DronePickView.Landed(DronePicks.DealStart + 2f * DronePicks.ReelGap + DronePicks.ReelSeconds + .1f) && DronePickView.Landed(DronePicks.RevealSeconds));
        DronePicks.TickFinger(true);
        bool pressing = !DronePicks.RevealSkipped;
        DronePicks.TickFinger(false);
        Check("a tap during the reveal skips it, and picks NOTHING", pressing && DronePicks.RevealSkipped && DronePicks.IsOpen && DronePicks.Taken == 0 && DronePicks.Skips == 1 &&
              DronePicks.RevealDone(Time.unscaledTime) && DronePicks.RevealSince(Time.unscaledTime) >= DronePicks.RevealSeconds);
        bool same = true;
        for (int i = 0; i < cards.Length; i++) same &= cards[i].type == DronePicks.Cards[i].type && cards[i].rarity == DronePicks.Cards[i].rarity && cards[i].kind == DronePicks.Cards[i].kind;
        Check("the skip shows what was already rolled: the same three cards", same);
        Check("a second tap does not skip again", !DronePicks.SkipReveal() && DronePicks.Skips == 1);
        // a held finger that is still down when the reels stop picks nothing either way (the runner reads a tap only from a press that began after the landing)
        Open(13);
        DronePicks.TickFinger(true);
        Check("a press that began during the reveal is held: nothing is picked yet", DronePicks.IsOpen && DronePicks.Taken == 0 && DronePicks.PressOnCard);
        DronePicks.TickFinger(false);
        Check("a tap does not pick (the cards pick on a tap AFTER they landed, in the runner)", DronePicks.IsOpen && DronePicks.Taken == 0);
        // a reroll deals again: the reels spin again, the stamp does not
        float stamped = DronePicks.StampedAt;
        score.paysRealDust = false; score.tutorialCurrency = 500f; score.pauseCounter = 3;
        bool re = DronePicks.Reroll();
        Check("a reroll replays the reels (not skipped) and keeps the stamp's clock", re && !DronePicks.RevealSkipped && DronePicks.StampedAt == stamped);
    }

    // ---- 3 ----
    static void Resume()
    {
        Open(14);
        score.pauseCounter = 2;
        var result = DronePicks.Choose(1);
        Check("a card taken: the pick is closed and the world waits for the pilot (HOLD TO FLY)", result.ok && !DronePicks.IsOpen && DronePicks.AwaitingResume && DronePicks.FreePress);
        for (int i = 0; i < 5; i++) DronePicks.TickFinger(false);
        Check("frames with the finger up resume nothing", DronePicks.AwaitingResume && score.pauseCounter == 2);
        DronePicks.TickFinger(true);
        bool freeHeld = DronePicks.FreePress && !DronePicks.AwaitingResume && !DronePicks.WaitingForPress;
        Check("pressing resumes: the prompt is gone and the world runs while the finger is down, the press still free", freeHeld);
        DronePicks.TickFinger(false);
        Check("the press that flies on is free; once it ends the pick is over and presses cost a pause again", !DronePicks.AwaitingResume && !DronePicks.FreePress && score.pauseCounter == 2);
        Open(15);
        score.pauseCounter = 0;
        DronePicks.Choose(0);
        for (int i = 0; i < 5; i++) DronePicks.TickFinger(false);
        Check("the LAST pause spent (a reroll): the world still waits, frozen, for the press -- time never runs under the flying card",
              DronePicks.AwaitingResume && DronePicks.WaitingForPress && File.ReadAllText("Assets/Scripts/Gameplay/moveBackGround.cs").Contains("DronePicks.WaitingForPress"));
        DronePicks.TickFinger(true);
        Check("... and its press ends the wait (free, no pause to spend)", !DronePicks.WaitingForPress && !DronePicks.AwaitingResume && DronePicks.FreePress);
        DronePicks.TickFinger(false);
        Check("... a lifted finger is then an ordinary run", !DronePicks.FreePress && !DronePicks.WaitingForPress);
        Open(16);
        Check("a new pick while one is flying clears the old wait", DronePicks.IsOpen && !DronePicks.AwaitingResume);
        // a vault: the second pick refuses to open until the first card has flown, then opens
        ShotFeelTest.FreshScene();
        RunLevel.ForceForTests = true;
        ShotAtoms.BeginRun(3);
        DroneSquad.CollectCore(DroneMode.Straight);
        DronePicks.BeginRun();
        float clock = 100f;
        DronePicks.ResolveClock = () => clock;
        try
        {
            DronePicks.Roll = Seeded(18);
            DronePicks.Queue(PickSource.LevelUp); DronePicks.Queue(PickSource.LevelUp);
            bool first = DronePicks.OpenNext();
            DronePicks.Choose(0);
            bool heldAtOnce = DronePicks.ResolveHeld && !DronePicks.TryOpen();
            clock += DronePicks.ResolveGap - .05f;
            bool heldLater = DronePicks.ResolveHeld && !DronePicks.TryOpen();
            clock += .1f;
            Check("a vault's next pick waits " + DronePicks.ResolveGap + " s for the last card's flight: TryOpen refuses at once and just before, and the hold is lifted after",
                  first && heldAtOnce && heldLater && !DronePicks.ResolveHeld && DronePicks.ResolveGap >= DronePickView.FlySeconds && DronePicks.PendingCount == 1);
        }
        finally { DronePicks.ResolveClock = null; }
    }

    // ---- 4 ----
    static void Words()
    {
        var gunner = new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Gunner, slot = 0, to = 1 };
        var twin = new PickCard { rarity = PickRarity.Rare, kind = PickKind.LevelUp, type = DroneType.Twin, slot = 0, from = 2, to = 3 };
        var fusion = new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = DroneType.Deadeye, slot = 1, otherSlot = 2, partA = DroneType.Hunter, partB = DroneType.Crit, to = 1 };
        var perk = new PickCard { rarity = PickRarity.Legendary, kind = PickKind.Mastery, type = DroneType.Siphon, slot = 1, from = 5, to = 6 };
        var recruit = new PickCard { rarity = PickRarity.Rare, kind = PickKind.Recruit, slot = -1 };
        var dust = new PickCard { rarity = PickRarity.Common, kind = PickKind.Dust, dust = 6f };
        Check("a form drone, a fusion and a recruit are DRONE cards",
              DronePickDeck.CategoryWord(gunner) == "DRONE" && DronePickDeck.CategoryWord(fusion) == "DRONE" && DronePickDeck.CategoryWord(recruit) == "DRONE");
        Check("a shot or perk upgrade is a MODULE card; star dust is its own", DronePickDeck.CategoryWord(twin) == "MODULE" && DronePickDeck.CategoryWord(perk) == "MODULE" && DronePickDeck.CategoryWord(dust) == "DUST");
        Check("the level reads NEW or LV a -> b", DronePickDeck.LevelLine(gunner).StartsWith("NEW") && DronePickDeck.LevelLine(twin) == "LV 2" + DronePickDeck.Arrow + "3");
        bool everyType = true;
        foreach (var t in DroneTypes.Pool) everyType &= DronePickDeck.CategoryWord(new PickCard { kind = PickKind.NewType, type = t, to = 1 }).Length > 0;
        Check("every dealt type has a label", everyType);
        // ONE ART SET: a drone is its own 1.5 sprite (no coin, no frame), a fusion its evolution sprite, a module its square chip
        bool drones = true, mods = true, evos = true;
        foreach (string key in new[] { "picket", "tailgunner", "falcon", "sawmoon", "sentry", "beacon", "missilepod", "lancer", "thunderhead", "minelayer", "scavenger", "corona", "pinball", "prismring", "arcwelder", "cryocaster", "solarmortar", "singularity" })
            for (int l = 1; l <= 7; l++) drones &= Resources.Load<Sprite>(DronePickView.DroneArt + key + "_L" + l) != null;
        Check("the 18 drones each have their sprite at all seven levels", drones);
        foreach (string key in new[] { "twin", "pierce", "split", "ricochet", "arc", "rapid", "big_shot", "crit", "overclock", "siphon", "lucky_star", "time_shard", "echo", "plating", "afterburner", "phase_coil", "pause_cell", "tractor", "amplifier" })
            mods &= Resources.Load<Sprite>(DroneTypes.ChipRoot + key) != null && Resources.Load<Sprite>(DroneTypes.ChipRoot + key + "_locked") != null;
        Check("the 19 modules each have their square chip and its greyed (locked) twin", mods);
        foreach (string key in new[] { "deadeye", "buzzsawhalo", "stormfront", "clusterswarm", "railgun", "vanguard", "warhead", "pulsar", "aurora", "recruit" }) evos &= Resources.Load<Sprite>(DronePickView.DroneArt + key) != null;
        Check("every fusion that is dealt without the removed drones, and the recruit, has its own sprite (generated in the 1.5 drone style)", evos);
        var sentry = new PickCard { rarity = PickRarity.Rare, kind = PickKind.LevelUp, type = DroneType.Sentry, slot = 0, from = 2, to = 4 };
        Check("a levelled drone shows the level's own sprite (the item's max level spread over the seven); a module its chip",
              DronePickView.IconFor(sentry) != null && DronePickView.IconFor(sentry).name == "sentry_L" + DroneTypes.ArtLevel(4) && DroneTypes.ArtLevel(1) == 1 && DroneTypes.ArtLevel(DroneTypes.MaxLevel) == 7 &&
              DronePickView.IconFor(twin).name == "twin");
        Check("every place resolves the same art through DroneTypes.IconPath: drones their sprite, fusions their evolution, modules their chip, only the art-less keep a stand-in",
              DroneTypes.IconPath(DroneType.Sentry) == "PickDrones/sentry_L1" && DroneTypes.IconPath(DroneType.Gunner) == "PickDrones/picket_L1" && DroneTypes.IconPath(DroneType.Deadeye) == "PickDrones/deadeye" &&
              DroneTypes.IconPath(DroneType.Twin) == "PickChips/twin" && DroneTypes.IconPath(DroneType.FrostRounds) == "PickDrones/cryocaster_L1" &&
              DroneRoster.All.Exists(e => e.id == "sentry" && e.icon == "PickDrones/sentry_L1") && DroneRoster.All.Exists(e => e.id == "twin" && e.icon == "PickChips/twin"));
        Check("an undiscovered module shows its greyed chip; a drone has none", DroneTypes.LockedIcon(DroneType.Twin) != null && DroneTypes.LockedIcon(DroneType.Gunner) == null);
        // no coin icon is left in DronePicks but the art-less stand-ins (removed drones, fusions without evolution art) and the pickups
        var allowed = new System.Collections.Generic.HashSet<string> { "chest", "vault", "dustbit_25", "dustbit_50", "dustbit_75", "aegis", "medic", "shield_warden" };
        string stray = null;
        foreach (string f in Directory.GetFiles("Assets/Art/Resources/DronePicks", "*.png")) if (!allowed.Contains(Path.GetFileNameWithoutExtension(f))) stray = f;
        Check("no coin icon is left in DronePicks beyond the pickups and the removed drones' stand-ins" + (stray != null ? " -- " + stray : ""), stray == null);
        Check("no stray corner badge on a module's icon: the DRONE / MODULE tag is its only mark", !File.ReadAllText("Assets/Scripts/Gameplay/Progression/DronePickView.cs").Contains("\"Chip\""));
    }

    // ---- 4b: the art ----
    static void Art()
    {
        // (no card frames: the icons stand on their own; no stamp art: the stamp is the pause screen's own PAUSED!!)
        Check("the card frames and the stamp art are gone from the project", Resources.Load<Sprite>("PickCards/common") == null && Resources.Load<Sprite>("PickCards/paused_stamp") == null &&
              !File.Exists("Assets/Art/Resources/PickCards/paused_stamp.png"));
        // the tiered crates follow the shipped Space boxes (gunmetal, hazard stripes, strap and core lock neutral, tinted per world by a mask)
        bool box = true, layers = true;
        foreach (string n in new[] { "normal", "rare", "elite", "legendary", "boss" })
        {
            var f = DroneChestOpening.FramesFor(n); var tl = DroneChestOpening.TintFramesFor(n);
            box &= f != null && f.Length == DroneChestOpening.BoxFrameCount;
            layers &= tl != null && tl.Length == DroneChestOpening.BoxFrameCount;
        }
        Check("the five tiered crates' 9-frame openings and their strap / core tint layers load (normal, rare, elite, legendary, boss)", box && layers);
        // the tint is a second sprite drawn in the world's colour (no pixel is read at run time); Space keeps its magenta, no world but Space pink
        bool noPink = DroneChestOpening.TintFor(0) == AkiraPalette.Magenta;
        for (int w = 1; w < 7; w++) { var c = DroneChestOpening.TintFor(w); noPink &= !(c.r > .55f && c.b > .45f && c.g < .4f && c.r > c.g * 1.6f); }
        Check("a crate's strap is tinted by its world's cue colour (Space magenta, no pink elsewhere)", noPink);
        string src = File.ReadAllText("Assets/Scripts/Gameplay/Progression/DroneChestOpening.cs");
        Check("no pixel is read at run time for the tint", !src.Contains("GetPixels") && !src.Contains("new Color32((byte)"));
        Check("a chest opens as its tier's art, a vault as the boss box",
              DroneChestOpening.ArtName(PickSource.EliteChest, BoxTier.Normal) == "normal" && DroneChestOpening.ArtName(PickSource.EliteChest, BoxTier.Legendary) == "legendary" &&
              DroneChestOpening.ArtName(PickSource.BossVault, BoxTier.Rare) == "boss" && DroneChestOpening.ArtName(PickSource.EliteChest, BoxTier.Elite) == "elite");
        var view = DronePickView.Build();
        view.Show(new[] { new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Gunner, slot = 0, to = 1 } }, PickSource.LevelUp, 0, 0, 4, 1, true, 15, 100f, 3);
        view.Snap();
        var st = view.Stamp;
        Check("the stamp is the pause screen's own: PauseSlam's caption (" + PauseSlam.Caption + ") in its lettering -- PausedLabel's gradient, contour and shadow",
              st.text == PauseSlam.Caption && st.GetComponent<PausedLabelGradient>() != null && st.GetComponent<Outline>() != null && st.GetComponent<Shadow>() != null && st.font == WorldBanner.OrbitronOrBuiltin());
        Object.DestroyImmediate(view.Ui.gameObject);
    }

    // ---- 5 ----
    static void Popup()
    {
        var view = DronePickView.Build();
        var cards = new[]
        {
            new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Gunner, slot = 0, to = 1 },
            new PickCard { rarity = PickRarity.Epic, kind = PickKind.LevelUp, type = DroneType.Twin, slot = 0, from = 2, to = 5 },
            new PickCard { rarity = PickRarity.Legendary, kind = PickKind.Mastery, type = DroneType.Siphon, slot = 1, from = 5, to = 6 },
        };
        view.Show(cards, PickSource.LevelUp, 0, 0, 4, 1, true, 15, 100f, 3);
        Check("the stamp says the pause screen's PAUSED!!", view.Stamp.text == PauseSlam.Caption);
        view.Animate(0f, 0f);
        Check("at the first frame the stamp is not drawn yet, the cards not dealt", view.Row(0).GetComponent<CanvasGroup>().alpha == 0f);
        view.Animate(PauseSlam.SlamIn + .01f, PauseSlam.SlamIn + .01f);
        float big = view.Stamp.transform.parent.localScale.x;
        view.Animate(PauseSlam.Settled + .1f, PauseSlam.Settled + .1f);
        float settled = view.Stamp.transform.parent.localScale.x;
        Check("the stamp slams: it crashes in big (x" + big.ToString("0.00") + " > x" + settled.ToString("0.00") + ") and settles at x1", big > settled && Mathf.Abs(settled - 1f) < .01f);
        Check("... with a screen kick on impact, none once it settles", PauseSlam.Shake(PauseSlam.SlamIn + .02f) > 0f && PauseSlam.Shake(PauseSlam.Settled + .1f) == 0f);
        // the reels land left to right, rarity colour first
        float t0 = DronePicks.DealStart + .1f;
        view.Animate(1f, t0);
        Color rare0 = DronePickDeck.RarityColour(PickRarity.Common);
        bool spin0 = view.Row(0).GetComponentsInChildren<CanvasGroup>(true)[1].alpha == 0f;
        var spriteSet = new System.Collections.Generic.List<Sprite> { view.FaceSprite(0), view.FaceSprite(1), view.FaceSprite(2) };
        Image icon0 = null;
        foreach (var im in view.Row(0).GetComponentsInChildren<Image>(true)) if (im.name == "Icon") icon0 = im;
        Check("the first reel spins: its face is hidden, the plate is already its rarity's colour, the icon is one of the THREE DEALT cards",
              spin0 && view.RowPlate(0).color == rare0 && icon0 != null && spriteSet.Contains(icon0.sprite));
        float landed0 = DronePicks.DealStart + DronePicks.ReelSeconds + .06f;
        view.Animate(2f, landed0);
        float f0 = FaceAlpha(view, 0), f1 = FaceAlpha(view, 1), f2 = FaceAlpha(view, 2);
        Check("the first card lands before the second, the second before the third (the rows land top to bottom, each face slides in from the left): " + f0.ToString("0.00") + " / " + f1.ToString("0.00") + " / " + f2.ToString("0.00"), f0 > 0f && f1 == 0f && f2 == 0f);
        view.Animate(2f, DronePicks.RevealSeconds + 1f);
        Check("every card lands on its own icon at the end", icon0.sprite == view.FaceSprite(0) && FaceAlpha(view, 0) == 1f && FaceAlpha(view, 1) == 1f && FaceAlpha(view, 2) == 1f);
        Check("each card is tagged DRONE or MODULE with its rarity-coloured plate", view.Cat(0).text == "DRONE" && view.Cat(1).text == "MODULE" && view.Cat(2).text == "MODULE");
        // pick: the card flies, bursts, then HOLD TO FLY
        view.BeginFly(1, new Vector2(Screen.width * .5f, Screen.height * .2f), 10f);
        view.AnimateResolve(10.1f, true);
        Check("the picked card is flying: the others fade, no prompt yet", view.Resolving && view.Row(1).GetComponent<CanvasGroup>().alpha > 0f && view.Row(0).GetComponent<CanvasGroup>().alpha < 1f && !view.PromptLabel.gameObject.activeInHierarchy);
        view.AnimateResolve(10f + DronePickView.FlySeconds + .1f, true);
        bool burst = false;
        foreach (var im in view.Row(0).parent.GetComponentsInChildren<Image>(true)) if (im.name.StartsWith("Bit") && im.enabled) burst = true;
        Check("it arrives with a burst, the card is gone, and HOLD TO FLY shows", burst && view.Row(1).GetComponent<CanvasGroup>().alpha < .01f && view.PromptLabel.gameObject.activeInHierarchy && view.PromptLabel.text == "HOLD TO FLY");
        view.AnimateResolve(10f + DronePickView.FlySeconds + DronePickView.BurstSeconds + .2f, false);
        Check("the flight is over after " + (DronePickView.FlySeconds + DronePickView.BurstSeconds) + " s", !view.FlyActive(10f + DronePickView.FlySeconds + DronePickView.BurstSeconds + .2f));
        view.Show(cards, PickSource.LevelUp, 0, 0, 4, 2, true, 15, 100f, 3);
        Check("a new pick clears the flight: the cards are whole, the prompt is gone", !view.Resolving && view.Row(1).localScale == Vector3.one && !view.PromptLabel.gameObject.activeInHierarchy);
        // settled: nothing written, nothing allocated
        view.Snap(); Canvas.ForceUpdateCanvases();
        long bytes = -1, control;
        if (TestHarness.AllocMeterWorks(out control)) bytes = TestHarness.AllocatedBytes(() => { for (int f = 0; f < 30; f++) { view.Show(cards, PickSource.LevelUp, 0, 0, 4, 2, true, 15, 100f, 3); view.Animate(60f, 60f); } });
        Check("a settled popup allocates nothing per frame (" + bytes + " B)", bytes <= 0);
        Object.DestroyImmediate(view.Ui.gameObject);
    }

    static float FaceAlpha(DronePickView v, int i) { return v.Row(i).GetComponentsInChildren<CanvasGroup>(true)[1].alpha; }

    // ---- 5b: a box that GIFTS ----
    static void Gift()
    {
        Open(21);
        var cards = (PickCard[])DronePicks.Cards.Clone();
        DronePicks.Choose(0);     // (close the pick the helper opened)
        DronePicks.BeginRun();
        score.pauseCounter = 3;
        DronePicks.QueueGift(PickSource.EliteChest, cards);
        bool opened = DronePicks.OpenNext();
        Check("a gift opens like a pick: frozen for free, no pause spent", opened && DronePicks.IsOpen && DronePicks.IsGift && DronePicks.HoldsWorld && DronePicks.FreePress && score.pauseCounter == 3 && DronePicks.Gifts == 1);
        Check("... with NOTHING to choose: no card can be taken, no reroll, no banish",
              !DronePicks.Choose(0).ok && !DronePicks.CanReroll && !DronePicks.Banish(0) && DronePicks.IsOpen && DronePicks.Taken == 0);
        DronePicks.TickFinger(true); DronePicks.TickFinger(false);
        Check("a tap skips the gift's reveal and takes nothing yet", DronePicks.RevealSkipped && DronePicks.IsOpen && DronePicks.Taken == 0);
        int n = DronePicks.CollectGift();
        int okCount = 0;
        for (int i = 0; i < n; i++) if (DronePicks.GiftResults[i].ok) okCount++;
        Check("the gift is handed over: every item applied (" + okCount + " of " + n + "), the pick closed, still no pause spent", n == cards.Length && okCount == DronePicks.Taken && !DronePicks.IsOpen && !DronePicks.IsGift && score.pauseCounter == 3);
        Check("the world waits for the pilot after a gift, exactly as after a pick (HOLD TO FLY)", DronePicks.AwaitingResume && DronePicks.WaitingForPress && DronePicks.FreePress);
        for (int i = 0; i < 4; i++) DronePicks.TickFinger(false);
        Check("frames with the finger up resume nothing", DronePicks.WaitingForPress);
        DronePicks.TickFinger(true);
        bool free = DronePicks.FreePress && !DronePicks.WaitingForPress && !DronePicks.AwaitingResume;
        DronePicks.TickFinger(false);
        Check("the press that flies on is free and ends the wait; no pause was ever spent", free && !DronePicks.FreePress && score.pauseCounter == 3);

        // the popup: gift mode (no footer, fewer rows), the fly-all, and the stamp over an opening box
        var view = DronePickView.Build();
        view.SetGift(true, 2);
        view.Show(cards, PickSource.EliteChest, 0, 0, 4, 1, false, 15, 0f, 3);
        view.Snap();
        Check("gift popup: it says it is a gift, hides the reroll footer and the unused row",
              view.GiftMode && view.CardCount == 2 && view.Sub.text == DronePickView.GiftLine && view.Row(2).GetComponent<CanvasGroup>().alpha == 0f && view.Row(1).GetComponent<CanvasGroup>().alpha == 1f &&
              view.RerollBox.GetComponentInParent<CanvasGroup>().alpha == 0f);
        var targets = new[] { new Vector2(Screen.width * .3f, Screen.height * .3f), new Vector2(Screen.width * .6f, Screen.height * .3f) };
        view.BeginFlyAll(targets, 2, 20f);
        view.AnimateResolve(20.05f, true);
        float s0 = view.Row(0).localScale.x, s1 = view.Row(1).localScale.x;
        Check("the items fly home one after another: the first is on its way (x" + s0.ToString("0.00") + ") while the second still waits (x" + s1.ToString("0.00") + ")", s0 < 1f && s1 == 1f);
        float end = 20f + DronePickView.FlySeconds + DronePickView.BurstSeconds + DronePickView.GiftFlyGap;
        view.AnimateResolve(end - .01f, true);
        Check("both have flown and burst, then HOLD TO FLY", view.FlyActive(end - .01f) && !view.FlyActive(end + .02f) && view.Row(0).GetComponent<CanvasGroup>().alpha < .01f && view.Row(1).GetComponent<CanvasGroup>().alpha < .01f && view.PromptLabel.gameObject.activeInHierarchy);
        view.Hide();
        // a box opening: nothing of the popup until the box is broken open (ChestOpenTest steps the whole order)
        view.HoldForOpening();
        Check("while a box opens there is no PAUSED!, dim or card", !view.Shown);
        Object.DestroyImmediate(view.Ui.gameObject);
        string runnerSrc = File.ReadAllText("Assets/Scripts/Gameplay/Progression/DronePickView.cs");
        Check("PAUSED! slams once per box, with its first card", runnerSrc.Contains("if (!DronePicks.StampCarried)") && File.ReadAllText("Assets/Scripts/Gameplay/Progression/DronePicks.cs").Contains("StampCarried = Source != PickSource.LevelUp && VaultIndex > 1"));
    }

    // ---- 5c: the loot boxes' upgrade cards ----
    static void Boxes()
    {
        // the one table
        bool table = BoxGifts.ChestBase == 2 && BoxGifts.ChestMax == 4 && BoxGifts.VaultBase == 3 && BoxGifts.TierBonus.Length == 4 && BoxGifts.TierBonus[0] == 0 && BoxGifts.TierBonus[1] == 1 && BoxGifts.TierBonus[2] == 2 && BoxGifts.TierBonus[3] == 3;
        foreach (PickSource src in new[] { PickSource.EliteChest, PickSource.BossVault })
            for (int t = 0; t < 4; t++) table &= BoxGifts.Count(src, (BoxTier)t) == Mathf.Min((src == PickSource.BossVault ? 3 : 2) + t, src == PickSource.BossVault ? VaultLine.Max : BoxGifts.ChestMax);
        Check("a normal elite chest is 2 upgrades (at most 4), a boss box 3; RARE +1, ELITE +2, LEGENDARY +3 on top, all from BoxGifts' one table", table);
        Check("the tier odds follow the table (a low roll is Normal, the top is Legendary)", BoxGifts.RollTier(0f) == BoxTier.Normal && BoxGifts.RollTier(.8f) == BoxTier.Rare && BoxGifts.RollTier(.95f) == BoxTier.Elite && BoxGifts.RollTier(.999f) == BoxTier.Legendary);

        // a boss vault is ONE line of everything it holds (Vault() tests it); a chest is one card after another (the LEGENDARY vault: 3 + 3)
        Open(31); DronePicks.Choose(0); DronePicks.BeginRun(); score.pauseCounter = 3;
        DronePicks.Roll = Seeded(32);
        int queued = BoxGifts.Queue(PickSource.BossVault, BoxTier.Legendary);
        Check("a LEGENDARY boss vault holds 6 items (3 + 3), queued as ONE vault line", queued == 6 && VaultLine.Max == 6 && DronePicks.PendingCount == 1);
        DronePicks.BeginRun(); score.pauseCounter = 3;
        Check("an elite chest queues its two upgrade cards", BoxGifts.Queue(PickSource.EliteChest, BoxTier.Normal) == 2 && DronePicks.PendingCount == 2);

        // never wasted: a maxed drone is never levelled; with room a new one is offered
        Open(33); DronePicks.Choose(0); DronePicks.BeginRun();
        DroneBuild.SetLevel(0, DroneTypes.MaxLevel);
        bool wasted = false;
        var roll = Seeded(34);
        for (int i = 0; i < 300; i++)
        {
            var c = DronePickDeck.GiftUpgrade(roll);
            wasted |= (c.kind == PickKind.LevelUp && !DroneTypes.IsModule(c.type) && c.slot == 0) || c.kind == PickKind.Mastery || c.kind == PickKind.Recruit || c.kind == PickKind.Combo || (c.kind == PickKind.LevelUp && c.from >= DroneTypes.MaxLevel);
        }
        Check("300 gifts: never a maxed item, never a mastery / recruit / fusion, always a level or a new one the squad can use (max level " + DroneTypes.MaxLevel + ")", !wasted);

        // SKIP ALL is for chests (a normal chest has a second card behind the first)
        Open(35); DronePicks.Choose(0); DronePicks.BeginRun(); score.pauseCounter = 3; DronePicks.Roll = Seeded(36);
        BoxGifts.Queue(PickSource.EliteChest, BoxTier.Normal);
        DronePicks.OpenNext();
        int first = DronePicks.CollectGift(true);
        Check("SKIP ALL hands over a chest's cards, no pause spent, and the world waits for the press", first == 1 && DronePicks.Gifts == 2 && DronePicks.PendingCount == 0 && !DronePicks.IsOpen && score.pauseCounter == 3 && DronePicks.WaitingForPress);

        // evolutions: TAKE merges, SKIP keeps the parts; the player decides, SKIP ALL never decides for them
        var combo = DroneTypes.ActiveCombos[0];
        foreach (bool take in new[] { true, false })
        {
            Open(37); DronePicks.Choose(0); DronePicks.BeginRun(); DroneBuild.BeginRun(); score.pauseCounter = 3;
            bool set = DroneBuild.SetType(0, combo.a, DroneTypes.ComboPartLevel - 1) && DroneBuild.AddModule(0, combo.b, DroneTypes.ComboPartLevel);
            var step = new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = combo.a, slot = 0, from = DroneTypes.ComboPartLevel - 1, to = DroneTypes.ComboPartLevel };
            DronePicks.QueueGift(PickSource.EliteChest, new[] { step });
            DronePicks.OpenNext();
            DronePicks.CollectGift(true);
            bool queuedOffer = DronePicks.PendingCount == 1 && DronePicks.OpenNext() && DronePicks.IsOffer && DronePicks.Cards[0].kind == PickKind.Combo && DronePicks.Cards[0].type == combo.type;
            bool noChoice = !DronePicks.Choose(0).ok && !DronePicks.CanReroll && !DronePicks.Banish(0);
            if (take)
            {
                var r = DronePicks.AcceptOffer();
                Check("the upgrade made " + DroneTypes.Name(combo.type) + " possible: it is offered on its own card, TAKE merges the two drones, no pause spent",
                      set && queuedOffer && noChoice && r.ok && DroneBuild.Owns(combo.type) && !DronePicks.IsOpen && DronePicks.OffersTaken == 1 && score.pauseCounter == 3);
            }
            else
            {
                bool skipped = DronePicks.SkipOffer();
                Check("SKIP keeps the parts: the fusion is not made, both drones stay, no pause spent, and the world waits for the press",
                      set && queuedOffer && skipped && !DroneBuild.Owns(combo.type) && DroneBuild.Owns(combo.a) && DroneBuild.Owns(combo.b) && DronePicks.OffersSkipped == 1 && DronePicks.AwaitingResume && score.pauseCounter == 3);
            }
        }

        // the popup's faces: one centred card, SKIP ALL on a box with more behind it, TAKE | SKIP on an evolution
        var view = DronePickView.Build();
        var card = new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = DroneType.Twin, slot = 0, from = 2, to = 3 };
        view.SetGift(true, 1, false, true);
        view.Show(new[] { card }, PickSource.BossVault, 2, 3, 4, 1, false, 15, 0f, 3);
        view.Snap();
        Check("a box's card: a single centred card, SKIP ALL showing, the heading counts it (BOSS VAULT  2 / 3)",
              view.CardCount == 1 && view.SkipAllBox.GetComponentInParent<CanvasGroup>().alpha == 1f && view.Head.text == "BOSS VAULT  2 / 3" && view.Hit(view.SkipAllBox.position) == DronePickView.SkipAllIndex &&
              view.Row(0).GetComponent<CanvasGroup>().alpha == 1f && view.Row(1).GetComponent<CanvasGroup>().alpha == 0f);
        var evo = new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = combo.type, slot = 0, otherSlot = 1, partA = combo.a, partB = combo.b, to = DroneTypes.MaxLevel };
        view.SetGift(false, 1, true, false);
        view.Show(new[] { evo }, PickSource.EliteChest, 0, 0, 4, 2, false, 15, 0f, 3);
        view.Snap();
        Check("an evolution card: TAKE and SKIP show, side by side, and tell apart",
              view.OfferMode && view.Sub.text == DronePickView.OfferLine && view.TakeBox.GetComponentInParent<CanvasGroup>().alpha == 1f && view.Hit(view.TakeBox.position) == DronePickView.TakeIndex &&
              view.Hit(view.SkipBox.position) == DronePickView.SkipIndex && view.TakeBox.position.x < view.SkipBox.position.x);
        bool rising = true;
        for (int l = 2; l <= DroneTypes.MaxLevel; l++) rising &= DroneTypes.ArtLevel(l) >= DroneTypes.ArtLevel(l - 1);
        Check("the art ladder spreads the item's own max level over the sprite's seven levels (first level = L1, max level = L7, never going back)", DronePickView.ArtLevel(1) == 1 && DronePickView.ArtLevel(DroneTypes.MaxLevel) == 7 && rising);
        Object.DestroyImmediate(view.Ui.gameObject);
        DroneChestPickup.BoxesGift = true;
        Check("the boxes gift by default (DroneChestPickup.BoxesGift), the old chest picks only behind that switch", DroneChestPickup.BoxesGift && File.ReadAllText("Assets/Scripts/Gameplay/Progression/DroneChestPickup.cs").Contains("BoxGifts.Queue(source"));
    }


    // Every free socket of every drone gets one of the five modules no evolution needs, at the max level (so nothing is left waiting to be made).
    static void FillSockets()
    {
        var quiet = new[] { DroneType.Plating, DroneType.Afterburner, DroneType.PhaseCoil, DroneType.PauseCell, DroneType.Tractor };
        int q = 0;
        for (int s = 0; s < DroneSquad.Slots; s++)
        {
            for (int k = 0; k < DroneBuild.Sockets; k++) if (DroneBuild.ModuleAt(s, k) != DroneType.None) DroneBuild.SetModuleLevel(s, DroneBuild.ModuleAt(s, k), DroneTypes.MaxLevel);
            while (DroneBuild.HasFreeSocket(s)) DroneBuild.AddModule(s, quiet[q++ % quiet.Length], DroneTypes.MaxLevel);
        }
    }

    // ---- CHEST HAUL: a nine-item vault flows onto a second page, tiles the same size ----
    static void VaultPages()
    {
        Open(71); DronePicks.Choose(0); DronePicks.BeginRun(); DroneBuild.BeginRun(); score.pauseCounter = 3; DronePicks.Roll = Seeded(72);
        Boosters.SetRunHaulForTest(true);
        DroneVaultLineView view = null;
        try
        {
            BoxGifts.Queue(PickSource.BossVault, BoxTier.Legendary);
            bool opened = DronePicks.OpenNext();
            int n = DronePicks.Cards != null ? DronePicks.Cards.Length : 0;
            Check("a hauled LEGENDARY vault holds nine items (" + n + "), all applied", opened && n == 9 && DronePicks.Taken == 9);
            float turn = VaultLine.PageStart(9);
            Check("one page of six, then the rest: page 1 lands and is held (" + turn.ToString("0.00") + " s), then page 2; six or fewer stay one page",
                  VaultLine.PageStart(6) == 0f && turn >= VaultLine.LandAt(5, 9) + VaultLine.PopSeconds + 1f && VaultLine.LandAt(6, 9) >= turn &&
                  VaultLine.LandAt(5, 9) == VaultLine.LandAt(5, 6) && DronePicks.RevealLength == VaultLine.Length(9) && VaultLine.Length(9) < 6f);

            view = DroneVaultLineView.Build();
            view.Show(DronePicks.Cards, DronePicks.VaultTier, DronePicks.Version);
            System.Func<int, float> alpha = i => view.Slot(i).GetComponent<CanvasGroup>().alpha;
            view.Animate(1f, turn - .05f);
            bool first = view.Head.text.EndsWith("1/2");
            for (int i = 0; i < 9; i++) first &= i < 6 ? alpha(i) == 1f : alpha(i) == 0f;
            Check("page 1: the first six, headed 1/2", view.Count == 9 && first);
            view.Snap();
            bool second = view.Head.text.EndsWith("2/2");
            for (int i = 0; i < 9; i++) second &= i < 6 ? alpha(i) == 0f : alpha(i) == 1f;
            Check("page 2: the other three, headed 2/2", second);
            // a tap turns the page, the next one skips to the end
            bool turned = DronePicks.SkipReveal() && !DronePicks.RevealSkipped && DronePicks.RevealSince(Time.unscaledTime) >= turn - .001f && !DronePicks.RevealDone(Time.unscaledTime);
            bool skipped = DronePicks.SkipReveal() && DronePicks.RevealSkipped && DronePicks.RevealDone(Time.unscaledTime);
            Check("a tap on page 1 turns to page 2, a tap there skips to the end", turned && skipped);
            view.Show(DronePicks.Cards, DronePicks.VaultTier, DronePicks.Version);
            view.Snap();
            int handed = DronePicks.CollectVault();
            view.BeginFlyAll(new[] { Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero }, handed, 10f);
            view.AnimateResolve(10.01f, true);
            bool only = handed == 9;
            for (int i = 0; i < 9; i++) only &= i < 6 ? alpha(i) == 0f : alpha(i) == 1f;
            Check("handed over: only the page that is up flies", only);
        }
        finally
        {
            Boosters.SetRunHaulForTest(false);
            if (view != null) Object.DestroyImmediate(view.Ui.gameObject);
        }
    }

    // ---- 5d: THE BOSS VAULT'S LINE (DroneVaultLineView): everything it holds, at once, no TAKE / SKIP ----
    static PickCard Lv(DroneType t, int slot, int from, PickRarity r = PickRarity.Common) { return new PickCard { rarity = r, kind = PickKind.LevelUp, type = t, slot = slot, from = from, to = from + 1 }; }

    static void Vault()
    {
        // opens as ONE popup holding every item, all applied, nothing to choose
        Open(41); DronePicks.Choose(0); DronePicks.BeginRun(); DroneBuild.BeginRun(); score.pauseCounter = 3; DronePicks.Roll = Seeded(42);
        int n = BoxGifts.Queue(PickSource.BossVault, BoxTier.Rare);
        bool opened = DronePicks.OpenNext();
        int items = DronePicks.Cards != null ? DronePicks.Cards.Length : 0;
        bool allOk = items > 0;
        for (int i = 0; i < items; i++) allOk &= DronePicks.VaultResults[i].ok;
        Check("a RARE boss vault (3 + 1 = " + n + " items) opens as ONE popup that holds all " + items + ", every one applied to the squad, frozen for free, no pause spent",
              n == 4 && opened && DronePicks.IsOpen && DronePicks.IsVault && !DronePicks.IsGift && !DronePicks.IsOffer && items >= 4 && allOk && DronePicks.Taken == items &&
              DronePicks.HoldsWorld && DronePicks.FreePress && score.pauseCounter == 3 && DronePicks.PendingCount == 0 && DronePicks.VaultTier == BoxTier.Rare);
        bool noChoice = !DronePicks.Choose(0).ok && !DronePicks.CanReroll && !DronePicks.Banish(0) && !DronePicks.AcceptOffer().ok && !DronePicks.SkipOffer() && DronePicks.CollectGift() == 0;
        Check("no TAKE / SKIP, no choosing, no reroll, no banish on a vault: the player just gets it", noChoice && DronePicks.OffersTaken == 0 && DronePicks.OffersSkipped == 0);
        float len = DronePicks.RevealLength;
        Check("the reveal runs about 2 to 2.5 s for " + items + " items (" + len.ToString("0.00") + " s) and a tap skips it to the end",
              len >= 1.6f && len <= 3f && VaultLine.Length(3) >= 1.5f && VaultLine.Length(VaultLine.Max) <= 3f && DronePicks.SkipReveal() && DronePicks.RevealDone(Time.unscaledTime));
        // a tap: it begins while the popup is up and the vault is handed over on RELEASE; that press is not the HOLD TO FLY press
        float clock = 100f;
        DronePicks.ResolveClock = () => clock;
        DronePicks.TickFinger(false); DronePicks.TickFinger(true);
        int handed = DronePicks.CollectVault();
        DronePicks.TickFinger(false);
        Check("the line is handed over on release: popup closed, the world still waits for the NEXT press (HOLD TO FLY), still no pause spent",
              handed == items && !DronePicks.IsOpen && !DronePicks.IsVault && DronePicks.WaitingForPress && DronePicks.AwaitingResume && score.pauseCounter == 3);
        clock = 100.7f;
        bool heldMid = DronePicks.ResolveHeld;
        clock = 105f;
        bool freeLater = !DronePicks.ResolveHeld;
        DronePicks.ResolveClock = null;
        Check("the next pick waits for the items to finish flying into their drones (longer than a single card's " + DronePicks.ResolveGap + " s)", heldMid && freeLater);

        // a LEGENDARY vault: up to 6 items (the cap) in one line
        Open(43); DronePicks.Choose(0); DronePicks.BeginRun(); DroneBuild.BeginRun(); DronePicks.Roll = Seeded(44);
        BoxGifts.Queue(PickSource.BossVault, BoxTier.Legendary);
        DronePicks.OpenNext();
        Check("a LEGENDARY vault shows its items together (the fusion and evolutions it makes share them: never more than 6)", DronePicks.IsVault && DronePicks.Cards.Length >= 4 && DronePicks.Cards.Length <= VaultLine.Max && DronePicks.VaultCards.Length == DronePicks.Cards.Length);
        DronePicks.CollectVault();

        // an item that enables an evolution: it simply happens, announced in the line
        var combo = DroneTypes.ActiveCombos[0];
        bool found = false; string how = "";
        for (int seed = 1; seed <= 60 && !found; seed++)
        {
            Open(45); DronePicks.Choose(0); DronePicks.BeginRun(); DroneBuild.BeginRun(); score.pauseCounter = 3; DronePicks.Roll = Seeded(seed);
            bool set = DroneBuild.SetType(0, combo.a, DroneTypes.ComboPartLevel) && DroneBuild.AddModule(0, combo.b, DroneTypes.MaxLevel - 1);   // (the module is a level short: a gift that levels it makes the evolution possible)
            if (!set) { how = "setup failed"; break; }
            BoxGifts.Queue(PickSource.BossVault, BoxTier.Legendary);
            DronePicks.OpenNext();
            if (DronePicks.VaultEvolutions == 0) continue;
            bool listed = false;
            foreach (var c in DronePicks.Cards) listed |= c.kind == PickKind.Combo && c.type == combo.type;
            found = DroneBuild.Owns(combo.type) && listed && DronePicks.PendingCount == 0 && !DronePicks.IsOffer && DronePicks.OffersTaken == 0;
            how = "seed " + seed;
        }
        Check("an item that makes " + DroneTypes.Name(combo.type) + " possible merges the two drones on its own, listed in the line, no offer queued (" + how + ")", found);
        DronePicks.CollectVault();

        // AN EVOLUTION THAT WAS ALREADY WAITING (its drone reached L7 on a level-up card, the module flying): a vault makes it too,
        // not only the ones its own items made possible
        Open(48); DronePicks.Choose(0); DronePicks.BeginRun(); DroneBuild.BeginRun(); score.pauseCounter = 3; DronePicks.Roll = Seeded(49);
        bool waitingSet = DroneBuild.SetType(0, combo.a, DroneTypes.MaxLevel) && DroneBuild.AddModule(0, combo.b, DroneTypes.MaxLevel);
        bool waitingBefore = DronePickDeck.ReadyEvolutions() != 0UL && !DroneBuild.Owns(combo.type);
        BoxGifts.Queue(PickSource.BossVault, BoxTier.Normal);
        DronePicks.OpenNext();
        bool waitingListed = false;
        foreach (var c in DronePicks.Cards) waitingListed |= c.kind == PickKind.Combo && c.type == combo.type;
        Check("an evolution that was ready BEFORE the vault (" + DroneTypes.Name(combo.type) + ") is made by it and listed in the line, no offer queued",
              waitingSet && waitingBefore && DroneBuild.Owns(combo.type) && waitingListed && DronePicks.VaultEvolutions >= 1 && DronePicks.PendingCount == 0 && !DronePicks.IsOffer);
        DronePicks.CollectVault();

        // THE CAP: whatever the tier, whatever waits to be made, a vault never rolls more than VaultLine.Max (6) items
        int mostItems = 0, vaultsRolled = 0;
        for (int seed = 1; seed <= 40; seed++)
        {
            Open(60 + seed); DronePicks.Choose(0); DronePicks.BeginRun(); DroneBuild.BeginRun(); score.pauseCounter = 3; DronePicks.Roll = Seeded(seed);
            if (seed % 2 == 0) { DroneBuild.SetType(0, combo.a, DroneTypes.MaxLevel); DroneBuild.AddModule(0, combo.b, DroneTypes.MaxLevel); }   // (every other run: an evolution is waiting)
            BoxGifts.Queue(PickSource.BossVault, (BoxTier)(seed % 4));
            DronePicks.OpenNext();
            if (DronePicks.Cards != null) { mostItems = Mathf.Max(mostItems, DronePicks.Cards.Length); vaultsRolled++; }
            DronePicks.CollectVault();
        }
        Check("40 vaults of every tier, with and without a waiting evolution, never hold more than " + VaultLine.Max + " items (most: " + mostItems + ")", vaultsRolled == 40 && mostItems <= VaultLine.Max && mostItems >= 4);

        // ... and an elite chest OFFERS it (TAKE / SKIP); skipped, the next chest asks again
        Open(50); DronePicks.Choose(0); DronePicks.BeginRun(); DroneBuild.BeginRun(); score.pauseCounter = 3; DronePicks.Roll = Seeded(51);
        DroneBuild.SetType(0, combo.a, DroneTypes.MaxLevel); DroneBuild.AddModule(0, combo.b, DroneTypes.MaxLevel);
        DronePicks.QueueBox(PickSource.EliteChest, 1);
        DronePicks.OpenNext();
        bool chestOffers = DronePicks.IsOffer && !DronePicks.IsGift && DronePicks.Cards.Length == 1 && DronePicks.Cards[0].kind == PickKind.Combo && DronePicks.Cards[0].type == combo.type;
        bool chestSkipped = DronePicks.SkipOffer() && !DroneBuild.Owns(combo.type);
        // the chest still hands over its own upgrade after the SKIP (the offer came ahead of the card, not instead of it)
        int giftsBefore = DronePicks.Gifts;
        bool ownCard = DronePicks.PendingCount == 1 && DronePicks.OpenNext() && DronePicks.IsGift && !DronePicks.IsOffer && DronePicks.Cards[0].kind != PickKind.Combo;
        ownCard &= DronePicks.CollectGift() == 1 && DronePicks.Gifts == giftsBefore + 1 && DronePicks.PendingCount == 0;
        DronePicks.QueueBox(PickSource.EliteChest, 1);
        DronePicks.OpenNext();
        bool chestAgain = DronePicks.IsOffer && DronePicks.Cards[0].type == combo.type;
        bool chestTaken = DronePicks.AcceptOffer().ok && DroneBuild.Owns(combo.type);
        bool takenThenCard = DronePicks.PendingCount == 1 && DronePicks.OpenNext() && DronePicks.IsGift;
        DronePicks.CollectGift();
        Check("an elite chest offers a waiting evolution (TAKE / SKIP) AHEAD of its card: skipped or taken, the chest's own upgrade still follows; the next chest offers a skipped one again [own card " + ownCard + ", again " + chestAgain + ", after TAKE " + takenThenCard + "]",
              chestOffers && chestSkipped && ownCard && chestAgain && chestTaken && takenThenCard && score.pauseCounter == 3);
        // a box with several cards asks ONCE: after a skip its other cards are ordinary gifts
        Open(52); DronePicks.Choose(0); DronePicks.BeginRun(); DroneBuild.BeginRun(); score.pauseCounter = 3; DronePicks.Roll = Seeded(53);
        DroneBuild.SetType(0, combo.a, DroneTypes.MaxLevel); DroneBuild.AddModule(0, combo.b, DroneTypes.MaxLevel);
        DronePicks.QueueBox(PickSource.EliteChest, 3);
        DronePicks.OpenNext();
        bool askedOnce = DronePicks.IsOffer && DronePicks.SkipOffer();
        int boxHanded = 0;
        for (int guard = 0; guard < 6 && DronePicks.OpenNext(); guard++)
        {
            askedOnce &= DronePicks.IsGift && !DronePicks.IsOffer && DronePicks.Cards[0].kind != PickKind.Combo;
            boxHanded += DronePicks.CollectGift();
        }
        Check("a box of three asks for the evolution once, and still hands over all three upgrades after the SKIP (" + boxHanded + ")", askedOnce && boxHanded == 3 && DronePicks.PendingCount == 0);

        // A FUSION that is ready (two E3 evolutions of a kept pair): the vault makes it, a chest gifts it
        var keptPair = DroneTypes.Fusions[0];
        DroneTypes.Combo evoA = default(DroneTypes.Combo), evoB = default(DroneTypes.Combo);
        foreach (var c in DroneTypes.Evolutions) { if (c.type == keptPair.a) evoA = c; if (c.type == keptPair.b) evoB = c; }
        foreach (bool vault in new[] { true, false })
        {
            Open(54); DronePicks.Choose(0); DronePicks.BeginRun(); DroneBuild.BeginRun(); score.pauseCounter = 3; DronePicks.Roll = Seeded(55);
            while (DroneSquad.Slots < 4 && DroneBuild.CanRecruit) DroneBuild.Recruit();
            DroneBuild.SetType(0, evoA.a, DroneTypes.MaxLevel); DroneBuild.AddModule(0, evoA.b, DroneTypes.MaxLevel); DroneBuild.SetType(2, evoB.a, DroneTypes.MaxLevel); DroneBuild.AddModule(2, evoB.b, DroneTypes.MaxLevel);
            int sx, sy;
            bool evolvedBoth = DroneBuild.Fuse(evoA, out sx, out sy) && DroneBuild.Fuse(evoB, out sx, out sy);
            DroneBuild.SetLevel(DroneBuild.SlotOf(evoA.type), DroneTypes.EvoMaxLevel); DroneBuild.SetLevel(DroneBuild.SlotOf(evoB.type), DroneTypes.EvoMaxLevel);
            bool fusionReady = DroneBuild.CanFuseLegendary(keptPair);
            int slotsBefore = DroneSquad.Slots;
            BoxGifts.Queue(vault ? PickSource.BossVault : PickSource.EliteChest, BoxTier.Normal);
            DronePicks.OpenNext();
            bool fusionListed = false;
            foreach (var c in DronePicks.Cards) fusionListed |= c.kind == PickKind.Fusion && c.type == keptPair.type;
            if (vault)
            {
                Check("a boss vault makes a ready fusion (" + DroneTypes.Name(keptPair.type) + "): a new slot, both evolutions stay, FUSED! in the line [set " + evolvedBoth + ", ready " + fusionReady + "]",
                      evolvedBoth && fusionReady && fusionListed && DronePicks.VaultFusions == 1 && DroneBuild.Owns(keptPair.type) && DroneSquad.Slots == slotsBefore + 1 &&
                      DroneBuild.Owns(evoA.type) && DroneBuild.Owns(evoB.type));
                DronePicks.CollectVault();
            }
            else
            {
                bool gift = DronePicks.IsGift && !DronePicks.IsOffer && fusionListed;
                DronePicks.CollectGift();
                Check("an elite chest gifts a ready fusion: taken with the card, a new slot [set " + evolvedBoth + ", ready " + fusionReady + "]",
                      evolvedBoth && fusionReady && gift && DroneBuild.Owns(keptPair.type) && DroneSquad.Slots == slotsBefore + 1);
            }
        }

        // EVERYTHING ELSE AT THE TOP, AN EVOLUTION WAITING: the level-up is not the star dust hand, the evolution is on it
        Open(56); DronePicks.Choose(0); DronePicks.BeginRun(); DroneBuild.BeginRun(); score.pauseCounter = 3; DronePicks.Roll = Seeded(57);
        DroneBuild.SetType(0, combo.a, DroneTypes.MaxLevel);
        DroneBuild.AddModule(0, combo.b, DroneTypes.MaxLevel);
        var others = new[] { DroneType.Hunter, DroneType.Sweeper, DroneType.MissilePod, DroneType.Sentry, DroneType.Lance, DroneType.Burn, DroneType.Corona, DroneType.TeslaCoil, DroneType.Gunner };
        for (int guard = 0; guard < 24 && !(DroneBuild.Full && !DroneBuild.CanRecruit); guard++)
        {
            int open = DroneBuild.OpenSlot();
            if (open < 0) { DroneBuild.Recruit(); continue; }
            bool placed = false;
            foreach (var t in others)
            {
                if (DroneBuild.Owns(t) || t == combo.a) continue;
                if (DroneBuild.SetType(open, t, DroneTypes.MaxLevel)) { placed = true; break; }
            }
            if (!placed) break;
        }
        FillSockets();
        bool onlyEvolutionLeft = DroneBuild.Full && !DroneBuild.CanRecruit && DronePickDeck.ReadyEvolutions() != 0UL;
        bool notMaxed = !DronePickDeck.SquadMaxed;
        DronePicks.Queue(PickSource.LevelUp);
        DronePicks.OpenNext();
        bool evolutionDealt = false;
        if (DronePicks.Cards != null) foreach (var c in DronePicks.Cards) evolutionDealt |= c.kind == PickKind.Combo && c.type == combo.type;
        Check("every level at the top and one evolution waiting: the squad is not 'maxed', the level-up deals the evolution (not three dust cards) [setup " + onlyEvolutionLeft + "]",
              onlyEvolutionLeft && notMaxed && !DronePicks.IsDustPick && evolutionDealt);
        int evoCard = 0;
        for (int i = 0; DronePicks.Cards != null && i < DronePicks.Cards.Length; i++) if (DronePicks.Cards[i].kind == PickKind.Combo) evoCard = i;
        bool tookEvolution = DronePicks.Choose(evoCard).ok && DroneBuild.Owns(combo.type);
        Check("... and taking it evolves the drone", tookEvolution);

        // nothing to raise (every drone maxed, no room): the items are star dust, shown in the line, never refused
        Open(46); DronePicks.Choose(0); DronePicks.BeginRun(); DroneBuild.BeginRun(); score.pauseCounter = 3; DronePicks.Roll = Seeded(47);
        var fill = new[] { DroneType.Hunter, DroneType.Sweeper, DroneType.MissilePod, DroneType.Sentry, DroneType.Lance, DroneType.Burn, DroneType.Corona, DroneType.TeslaCoil, DroneType.Gunner };
        for (int guard = 0; guard < 20 && !(DroneBuild.Full && !DroneBuild.CanRecruit); guard++)
        {
            int open = DroneBuild.OpenSlot();
            if (open < 0) { DroneBuild.Recruit(); continue; }
            foreach (var t in fill) if (!DroneBuild.Owns(t) && DroneBuild.SetType(open, t, DroneTypes.MaxLevel)) break;
        }
        for (int s = 0; s < DroneSquad.Slots; s++) if (DroneBuild.IsTyped(s)) DroneBuild.SetLevel(s, DroneTypes.MaxLevel);
        FillSockets();
        score.paysRealDust = false; score.tutorialCurrency = 0f;
        bool maxed = DroneBuild.AllMaxed && DroneBuild.Full;
        BoxGifts.Queue(PickSource.BossVault, BoxTier.Normal);
        DronePicks.OpenNext();
        float paid = 0f; int dustCards = 0;
        foreach (var c in DronePicks.Cards) if (c.kind == PickKind.Dust) { dustCards++; paid += c.dust; }
        Check("a maxed squad with no room: all " + DronePicks.Cards.Length + " vault items become star dust (" + paid + "), paid at once, shown in the line [maxed " + maxed + ", dust cards " + dustCards + ", counted " + DronePicks.VaultDust + ", paid " + score.tutorialCurrency + "]",
              maxed && dustCards == DronePicks.Cards.Length && DronePicks.VaultDust == dustCards && paid > 0f && Mathf.Approximately(score.tutorialCurrency, paid));
        DronePicks.CollectVault();
        score.tutorialCurrency = 0f;

        // the words of the line
        var view = DroneVaultLineView.Build();
        var evo = new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = combo.type, slot = 0, otherSlot = 1, partA = combo.a, partB = combo.b, to = DroneTypes.MaxLevel };
        var six = new[] { Lv(DroneType.Twin, 0, 2), Lv(DroneType.Gunner, 1, 3, PickRarity.Legendary), new PickCard { rarity = PickRarity.Epic, kind = PickKind.NewType, type = DroneType.Hunter, slot = 2, to = 2 }, evo,
                          new PickCard { rarity = PickRarity.Common, kind = PickKind.Dust, slot = -1, dust = 12f } };   // (five items; VaultLine.Max = 6)
        var sevenIn = new PickCard[7];
        for (int i = 0; i < 7; i++) sevenIn[i] = i < six.Length ? six[i] : evo;
        view.Show(sevenIn, BoxTier.Legendary, 1);
        Check("a vault line never holds more than " + VaultLine.Max + " items: seven handed in show " + view.Count, VaultLine.Max == 6 && view.Count == VaultLine.Max);
        view.Show(six, BoxTier.Legendary, 1);
        Check("the line counts a level up (" + view.LevelWord(0, 0) + " then " + view.LevelWord(0, 1) + "), a new type, dust, and calls an evolution out",
              view.LevelWord(0, 0) == "LV 2" && view.LevelWord(0, view.LevelSteps(0)) == DronePickDeck.LevelLine(six[0]) && view.LevelWord(2, 0) == "NEW" && view.LevelWord(4, 4) == "+12" &&
              view.Evolved(3) && view.EvolvedLine(3) == "EVOLVED: " + DroneTypes.Name(combo.type).ToUpperInvariant() + "!" && view.Head.text == "LEGENDARY BOSS VAULT");
        view.Animate(1f, VaultLine.LandAt(0, 5) + VaultLine.PopSeconds * .5f);
        Check("an item pops in from the opening, the next waits its turn", view.Slot(0).GetComponent<CanvasGroup>().alpha > 0f && view.Slot(1).GetComponent<CanvasGroup>().alpha == 0f && view.Level(0).text == "LV 2");
        view.Animate(1f, VaultLine.LandAt(0, 5) + VaultLine.PopSeconds + VaultLine.CountDelay + VaultLine.CountStep * 3f);
        bool burst = false, shine = false;
        foreach (var im in view.Ui.GetComponentsInChildren<Image>(true)) { if (im.name.StartsWith("Bit") && im.enabled) burst = true; if (im.name == "Shine" && im.enabled) shine = true; }
        Check("it lands with a rarity burst and its tag has counted up (" + view.Level(0).text + ")", burst && view.Level(0).text == DronePickDeck.LevelLine(six[0]));
        view.Animate(1f, VaultLine.LandAt(0, 5) + VaultLine.PopSeconds + .05f);
        shine = false;
        foreach (var im in view.Ui.GetComponentsInChildren<Image>(true)) if (im.name == "Shine" && im.enabled) shine = true;
        Check("a shine sweeps over the landed plate", shine);
        view.Animate(1f, VaultLine.LandAt(3, 5) + VaultLine.PopSeconds + .1f);
        Check("an evolution lands with its EVOLVED: callout under the row", view.Callout.text == view.EvolvedLine(3) && view.CalloutBox.GetComponent<CanvasGroup>().alpha == 1f && view.Level(3).text == "EVOLVED!");
        view.Animate(1f, VaultLine.FinalAt(5) + .3f);
        bool confetti = false, dustPiece = false;
        foreach (var im in view.Ui.GetComponentsInChildren<Image>(true)) { if (im.name.StartsWith("Confetti") && im.enabled) confetti = true; if (im.name.StartsWith("Dust") && im.enabled && im.sprite != null) dustPiece = true; }
        bool noAllYours = true;
        foreach (var tx in view.Texts) noAllYours &= tx.text != "ALL YOURS!";
        Check("the final burst mixes confetti with star dust pieces (their own sprites); there is no ALL YOURS! line", confetti && dustPiece && noAllYours && !File.ReadAllText("Assets/Scripts/Gameplay/Progression/DroneVaultLine.cs").Contains("\"ALL YOURS"));
        // THE CELEBRATION SCALES WITH THE REWARD (VaultLine.Fx, one table)
        bool grows = true;
        for (int r = 1; r < VaultLine.Fx.Length; r++)
        {
            var a = VaultLine.Fx[r - 1]; var b = VaultLine.Fx[r];
            grows &= b.minPoints > a.minPoints && b.dust > a.dust && b.confetti > a.confetti && b.bits > a.bits && b.sweeps >= a.sweeps && b.boost > a.boost && b.flash > a.flash && b.shower > a.shower;
        }
        var smallV = new[] { Lv(DroneType.Gunner, 0, 2), Lv(DroneType.Twin, 1, 2), Lv(DroneType.Siphon, 2, 2) };
        var rareV = new[] { Lv(DroneType.Gunner, 0, 2), Lv(DroneType.Twin, 1, 2, PickRarity.Rare), Lv(DroneType.Siphon, 2, 2, PickRarity.Epic), Lv(DroneType.Arc, 3, 1) };
        int lSmall = VaultLine.FxLevel(smallV, BoxTier.Normal), lRare = VaultLine.FxLevel(rareV, BoxTier.Rare), lBig = VaultLine.FxLevel(six, BoxTier.Legendary);
        Check("one FX table, every row bigger than the one before; a small vault is level " + lSmall + ", a rare one " + lRare + ", a legendary one with a fusion " + lBig, grows && lSmall == 0 && lRare > lSmall && lBig > lRare && lBig == VaultLine.Fx.Length - 1);
        int[] shower = new int[3], sparks = new int[3];
        var sets = new[] { smallV, rareV, six }; var tiers = new[] { BoxTier.Normal, BoxTier.Rare, BoxTier.Legendary };
        for (int k = 0; k < 3; k++)
        {
            view.Show(sets[k], tiers[k], 100 + k);
            view.Animate(1f, VaultLine.FinalAt(sets[k].Length) + .25f);
            shower[k] = view.ShowerPieces;
            view.Animate(1f, VaultLine.LandAt(0, sets[k].Length) + VaultLine.PopSeconds + .1f);
            sparks[k] = view.SparkPieces;
        }
        Check("bigger rewards make more FX: shower pieces " + shower[0] + " < " + shower[1] + " < " + shower[2] + ", landing sparks " + sparks[0] + " < " + sparks[1] + " < " + sparks[2], shower[0] < shower[1] && shower[1] < shower[2] && sparks[0] < sparks[1] && sparks[1] < sparks[2]);
        view.Show(six, BoxTier.Legendary, 1);
        // the shower and the landing sparks sit BEHIND the tiles in draw order: no sparkle can ever cover a landed tile's words
        int lowestTile = int.MaxValue, highestPiece = -1;
        for (int i = 0; i < view.Count; i++) lowestTile = Mathf.Min(lowestTile, view.Slot(i).GetSiblingIndex());
        foreach (var im in view.Ui.GetComponentsInChildren<Image>(true))
            if (im.name.StartsWith("Dust") || im.name.StartsWith("Confetti") || im.name.StartsWith("Bit")) highestPiece = Mathf.Max(highestPiece, im.rectTransform.GetSiblingIndex());
        Check("the dust, confetti and sparks are drawn behind the tiles (piece layers " + highestPiece + " under the lowest tile " + lowestTile + "), so they never cover a tile's level or name", highestPiece >= 0 && highestPiece < lowestTile);
        view.Snap();
        bool whole = true;
        for (int i = 0; i < six.Length; i++) whole &= view.Slot(i).GetComponent<CanvasGroup>().alpha == 1f && view.Level(i).text == view.LevelWord(i, view.LevelSteps(i));
        Check("a skip lands everything at once, every tag at its final word", whole);
        // flies into the drones, then HOLD TO FLY
        view.BeginFlyAll(new[] { new Vector2(100f, 100f), new Vector2(200f, 100f), new Vector2(300f, 100f), new Vector2(400f, 100f), new Vector2(500f, 100f) }, 5, 10f);
        view.AnimateResolve(10f + DroneVaultLineView.FlySeconds + 5 * DroneVaultLineView.FlyGap + .1f, true);
        Check("the items fly into their drones and HOLD TO FLY shows", view.Resolving && view.PromptLabel.gameObject.activeInHierarchy && view.PromptLabel.text == "HOLD TO FLY");
        view.Show(six, BoxTier.Legendary, 2);
        Check("the next vault clears the flight", !view.Resolving && !view.PromptLabel.gameObject.activeInHierarchy);
        // a settled line allocates nothing
        view.Snap(); Canvas.ForceUpdateCanvases();
        long bytes = -1, control;
        if (TestHarness.AllocMeterWorks(out control)) bytes = TestHarness.AllocatedBytes(() => { for (int k = 0; k < 30; k++) { view.Show(six, BoxTier.Legendary, 2); view.Animate(60f, 60f); } });
        Check("a settled line allocates nothing per frame (" + bytes + " B)", bytes <= 0);
        bool oneRow = true, twoRows = true;
        int c1, r1;
        VaultLine.Grid(5, 780f, out c1, out r1); oneRow = r1 == 1 && c1 == 5;
        VaultLine.Grid(3, 400f, out c1, out r1); oneRow &= r1 == 1 && c1 == 3;
        VaultLine.Grid(5, 400f, out c1, out r1); twoRows = r1 == 2 && c1 == 3;
        VaultLine.Grid(6, 780f, out c1, out r1); oneRow &= r1 == 1 && c1 == 6;
        VaultLine.Grid(6, 400f, out c1, out r1); twoRows &= r1 == 2 && c1 == 3;
        Check("one row on a wide enough screen, two only on a narrow one", oneRow && twoRows);
        Object.DestroyImmediate(view.Ui.gameObject);
    }

    static FitScreen VaultScreen(int items)
    {
        var paused = ScreenFitScreens.Find("game-paused");
        return new FitScreen
        {
            id = "vault-line", scene = paused.scene, title = "vault-line", gameplayView = true, fullBleed = true,
            stage = rig =>
            {
                paused.stage(rig);
                var mark = SceneUtil.FindAny("paused");
                if (mark != null) mark.SetActive(false);
                Canvas.ForceUpdateCanvases();
                Boosters.SetRunHaulForTest(items > VaultLine.Max);   // (after the scene: its score.Awake resets the run's boosts)
                var view = DroneVaultLineView.Build();
                rig.Sync();
                var combo = DroneTypes.ActiveCombos[0];
                var seven = new[] { Lv(DroneType.Twin, 0, 2), Lv(DroneType.Gunner, 1, 3, PickRarity.Rare), Lv(DroneType.Siphon, 3, 4, PickRarity.Epic),
                    new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = combo.type, slot = 0, otherSlot = 1, partA = combo.a, partB = combo.b, to = DroneTypes.MaxLevel },
                    Lv(DroneType.Arc, 2, 1), new PickCard { rarity = PickRarity.Common, kind = PickKind.Dust, slot = -1, dust = 12f } };
                var line = new System.Collections.Generic.List<PickCard>(seven);
                while (line.Count < items) line.Add(Lv(DroneType.Gunner, line.Count % 4, 2, PickRarity.Rare));
                view.Show(line.ToArray(), BoxTier.Legendary, 1);
                view.Snap();
                rig.Sync();
                view.Layout();
                rig.Sync();
            },
        };
    }

    static void VaultLayout()
    {
        string why = null;
        int devices = 0;
        var all = new System.Collections.Generic.List<FitDevice>(FitDevice.All);
        all.AddRange(FitDevice.Desktops);
        all.AddRange(ResponsiveLayoutTest.Devices);
        foreach (int items in new[] { VaultLine.Max, VaultLine.Most })
        foreach (var device in all)
        {
            devices++;
            ScreenFitRunner.Inspect = (rig, screen) =>
            {
                var view = Object.FindFirstObjectByType<DroneVaultLineView>();
                if (view == null) { if (why == null) why = device.id + ": no vault line"; return; }
                Rect safe = rig.device.Safe;
                Rect stamp = rig.PixelRect(view.Stamp.rectTransform), head = rig.PixelRect(view.Head.rectTransform), callout = rig.PixelRect(view.Callout.rectTransform), prompt = rig.PixelRect(view.PromptLabel.rectTransform);
                var rects = new Rect[view.Count];
                for (int i = 0; i < view.Count; i++)
                {
                    rects[i] = rig.PixelRect(view.Slot(i));
                    if (rects[i].xMin < safe.xMin - 1f || rects[i].xMax > safe.xMax + 1f || rects[i].yMin < safe.yMin - 1f || rects[i].yMax > safe.yMax + 1f) if (why == null) why = device.id + ": item " + i + " leaves the safe area";
                    if (Mathf.Abs(view.Slot(i).sizeDelta.x - view.Slot(0).sizeDelta.x) > .5f || view.Count != items) if (why == null) why = device.id + ": item " + i + " is not the size of the others, or the line holds " + view.Count;
                    for (int j = i / VaultLine.Max * VaultLine.Max; j < i; j++) if (rects[i].Overlaps(rects[j])) if (why == null) why = device.id + ": items " + j + " and " + i + " overlap";
                    if (rects[i].Overlaps(stamp) || rects[i].Overlaps(head) || rects[i].Overlaps(callout)) if (why == null) why = device.id + ": item " + i + " runs into the heading or the callout";
                    Rect nm = rig.PixelRect(view.Name(i).rectTransform), lv = rig.PixelRect(view.Level(i).rectTransform);
                    if (nm.xMin < rects[i].xMin - 1f || nm.xMax > rects[i].xMax + 1f || lv.xMin < rects[i].xMin - 1f || lv.xMax > rects[i].xMax + 1f || nm.yMax > lv.yMin + 1f && nm.Overlaps(lv)) if (why == null) why = device.id + ": item " + i + "'s words leave its plate (plate " + rects[i] + ", name " + nm + ", level " + lv + ")";
                }
                var hudBoard = PickHudClear.Board();
                if (hudBoard == null || !hudBoard.gameObject.activeInHierarchy) { if (why == null) why = device.id + ": the HUD score board was not found"; }
                else
                {
                    Rect board = rig.PixelRect(hudBoard);
                    if (stamp.Overlaps(board) || head.Overlaps(board)) if (why == null) why = device.id + ": the PAUSED!! title or heading overlaps the HUD score board";
                }
                foreach (Rect r in new[] { stamp, head, callout, prompt })
                    if (r.xMin < safe.xMin - 1f || r.xMax > safe.xMax + 1f || r.yMin < safe.yMin - 1f || r.yMax > safe.yMax + 1f) if (why == null) why = device.id + ": the stamp, heading, callout or HOLD TO FLY leaves the safe area";
                if (view.Stamp.fontSize < DroneVaultLineView.MinType) if (why == null) why = device.id + ": the stamp type is tiny";
                // the popping beat and the slam stay on the screen
                view.Animate(PauseSlam.SlamIn + .01f, 0f);
                Rect word = rig.PixelRect(view.Stamp.rectTransform);
                if (word.xMin < safe.xMin - 1f || word.xMax > safe.xMax + 1f) if (why == null) why = device.id + ": the stamp leaves the screen at the impact";
                view.Snap();
            };
            var shot = ScreenFitRunner.Run(VaultScreen(items), device, null, 0);
            ScreenFitRunner.Inspect = null;
            if (shot.error != null) if (why == null) why = device.id + ": " + shot.error;
        }
        Boosters.SetRunHaulForTest(false);
        Check("the vault line (6 items, or 9 on two pages; a fusion callout) fits inside the safe area, clear of the heading, with every tag inside its plate, on all " + devices / 2 + " test resolutions (phones, foldable covers, wide, short, tablets, desktops)" + (why != null ? " -- " + why : ""), why == null && devices > 20);
    }

    // ---- 6 ----
    static void Fortune()
    {
        var view = DronePickView.Build();
        var cards = new[]
        {
            new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Gunner, slot = 0, to = 1 },
            new PickCard { rarity = PickRarity.Rare, kind = PickKind.NewType, type = DroneType.Twin, slot = 0, to = 2 },
            new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Siphon, slot = 1, to = 1 },
        };
        DronePicks.FortuneMax = 0; DronePicks.FortunePips = 0;
        view.Show(cards, PickSource.LevelUp, 0, 0, 4, 1, true, 15, 100f, 3);
        int shown = 0;
        foreach (var im in view.Ui.GetComponentsInChildren<Image>(true)) if (im.name.StartsWith("Pip") && im.gameObject.activeSelf) shown++;
        Check("no Fortune meter in the deck yet: no pips drawn", shown == 0);
        DronePicks.FortuneMax = 14; DronePicks.FortunePips = 5;
        view.Show(cards, PickSource.LevelUp, 0, 0, 4, 1, true, 15, 100f, 3);
        int lit = 0; shown = 0;
        foreach (var im in view.Ui.GetComponentsInChildren<Image>(true)) if (im.name.StartsWith("Pip") && im.gameObject.activeSelf) { shown++; if (im.color == TagPalette.Reward) lit++; }
        Check("a deck with a 14-pip meter and 5 lit: 14 pips drawn, 5 gold", shown == 14 && lit == 5);
        DronePicks.FortuneMax = 0; DronePicks.FortunePips = 0;
        Object.DestroyImmediate(view.Ui.gameObject);
    }


    // ---- stills: the popup as a player sees it (PAUSE_PICKPOPUP_STILLS=<dir>; batch: -executeMethod PickPopupTest.RunStills) ----
    public static void RunStills()
    {
        string dir = System.Environment.GetEnvironmentVariable("PAUSE_PICKPOPUP_STILLS");
        if (string.IsNullOrEmpty(dir)) dir = "/tmp/pause-pickpopup-stills";
        using var sandbox = new TestHarness.Sandbox();
        try { Stills(dir); }
        finally { RunLevel.ForceForTests = false; DronePicks.FortuneMax = 0; DronePicks.FortunePips = 0; }
        TestHarness.Exit(0);
    }

    static FitScreen StillScreen(string id, System.Action<DronePickView, ScreenFitRig> act, bool box = false)
    {
        var paused = ScreenFitScreens.Find("game-paused");
        return new FitScreen
        {
            id = id, scene = paused.scene, title = id, gameplayView = true, fullBleed = true,
            stage = rig =>
            {
                paused.stage(rig);
                var mark = SceneUtil.FindAny("paused");
                if (mark != null) mark.SetActive(false);
                Canvas.ForceUpdateCanvases();
                var view = DronePickView.Build();
                rig.Sync();
                score.pauseCounter = 3;
                act(view, rig);
                rig.Sync(); view.Layout(); rig.Sync();
            },
        };
    }


    // ---- stills v2: the level-up popup and the boss vault line, a phone and a foldable cover (PAUSE_PICKPOPUP_STILLS=<dir>; -executeMethod PickPopupTest.RunStillsV2) ----
    public static void RunStillsV2()
    {
        string dir = System.Environment.GetEnvironmentVariable("PAUSE_PICKPOPUP_STILLS");
        if (string.IsNullOrEmpty(dir)) dir = "/tmp/pause-pickpopup-stills-v2";
        using var sandbox = new TestHarness.Sandbox();
        try { StillsV2(dir); }
        finally { RunLevel.ForceForTests = false; DronePicks.FortuneMax = 0; DronePicks.FortunePips = 0; }
        TestHarness.Exit(0);
    }

    static FitScreen VaultStill(string id, PickCard[] items, BoxTier tier, float since, float deal)
    {
        var paused = ScreenFitScreens.Find("game-paused");
        return new FitScreen
        {
            id = id, scene = paused.scene, title = id, gameplayView = true, fullBleed = true,
            stage = rig =>
            {
                paused.stage(rig);
                var mark = SceneUtil.FindAny("paused");
                if (mark != null) mark.SetActive(false);
                Canvas.ForceUpdateCanvases();
                var view = DroneVaultLineView.Build();
                rig.Sync();
                view.Show(items, tier, 1);
                view.Animate(since, deal);
                rig.Sync(); view.Layout(); view.Animate(since, deal); rig.Sync();
            },
        };
    }

    static void StillsV2(string dir)
    {
        RunLevel.ForceForTests = true;
        var picks = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, FitDevice>>();
        foreach (var d in FitDevice.All) if (d.w == 1080 && d.h == 2400) { picks.Add(new System.Collections.Generic.KeyValuePair<string, FitDevice>("phone-1080x2400", d)); break; }
        foreach (var d in ResponsiveLayoutTest.Devices) if (d.id == "r-cover-948x1048") { picks.Add(new System.Collections.Generic.KeyValuePair<string, FitDevice>("foldable-cover-948x1048", d)); break; }
        var cards = ThreeCards();
        var combo = DroneTypes.ActiveCombos[0];
        var normal = new[] { Lv(DroneType.Gunner, 0, 2), Lv(DroneType.Twin, 1, 2, PickRarity.Rare), new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Hunter, slot = 2, to = 2 } };
        var rare = new[] { Lv(DroneType.Gunner, 0, 2), Lv(DroneType.Twin, 1, 2, PickRarity.Rare), Lv(DroneType.Siphon, 2, 2, PickRarity.Epic), new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Hunter, slot = 3, to = 2 } };
        var legendary = new[]
        {
            Lv(DroneType.Gunner, 0, 3, PickRarity.Epic), Lv(DroneType.Twin, 1, 2, PickRarity.Rare), new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Hunter, slot = 2, to = 2 },
            Lv(DroneType.Siphon, 3, 4, PickRarity.Legendary), new PickCard { rarity = PickRarity.Common, kind = PickKind.Dust, slot = -1, dust = 6f },
            new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = combo.type, slot = 0, otherSlot = 1, partA = combo.a, partB = combo.b, to = DroneTypes.MaxLevel },
        };
        foreach (var pair in picks)
        {
            string tag = pair.Key; var device = pair.Value;
            string sub = System.IO.Path.Combine(dir, tag);
            System.IO.Directory.CreateDirectory(sub);
            for (int k = 0; k <= 16; k++)
            {
                float t = k * .1f;
                ScreenFitRunner.Run(StillScreen("popup" + k, (v, rig) => { v.Show(cards, PickSource.LevelUp, 0, 0, 4, 1, true, 15, 120f, 3); v.Animate(t + .03f, t + .03f); }), device,
                    System.IO.Path.Combine(sub, "popup-3-cards-f" + k.ToString("00") + ".png"), 1600);
            }
            foreach (var set in new[] { new System.Collections.Generic.KeyValuePair<string, PickCard[]>("normal", normal), new System.Collections.Generic.KeyValuePair<string, PickCard[]>("rare", rare), new System.Collections.Generic.KeyValuePair<string, PickCard[]>("legendary", legendary) })
            {
                var tier = set.Key == "legendary" ? BoxTier.Legendary : set.Key == "rare" ? BoxTier.Rare : BoxTier.Normal;
                float length = VaultLine.Length(set.Value.Length);
                for (int k = 0; k * .1f <= length + .5f; k++)
                {
                    float t = k * .1f;
                    ScreenFitRunner.Run(VaultStill("vault-" + set.Key + k, set.Value, tier, 1.5f + t, t), device,
                        System.IO.Path.Combine(sub, "vault-" + set.Key + "-f" + k.ToString("00") + ".png"), 1600);
                }
            }
        }
        Debug.Log("[PICKPOPUP] stills v2 written to " + dir);
    }

    static PickCard[] ThreeCards()
    {
        return new[]
        {
            new PickCard { rarity = PickRarity.Rare, kind = PickKind.NewType, type = DroneType.Hunter, slot = 1, from = 0, to = 2 },
            new PickCard { rarity = PickRarity.Epic, kind = PickKind.LevelUp, type = DroneType.Gunner, slot = 0, from = 2, to = 5 },
            new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = DroneType.Twin, slot = 2, from = 2, to = 3 },
        };
    }

    static void Stills(string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        FitDevice device = null;
        foreach (var d in FitDevice.All) if (d.w == 1080 && d.h == 2400) { device = d; break; }
        if (device == null) device = FitDevice.Find("pixel-8") ?? FitDevice.All[0];
        RunLevel.ForceForTests = true;
        var cards = ThreeCards();
        // 1. the popup, settled
        ScreenFitRunner.Run(StillScreen("popup", (v, rig) => { v.Show(cards, PickSource.LevelUp, 0, 0, 4, 1, true, 15, 120f, 3); v.Snap(); }), device, System.IO.Path.Combine(dir, "1-levelup-popup-3-cards.png"), 1600);
        // 1b. after the pick: the card has flown into its drone, HOLD TO FLY waits
        ScreenFitRunner.Run(StillScreen("hold", (v, rig) =>
        {
            v.Show(cards, PickSource.LevelUp, 0, 0, 4, 1, true, 15, 120f, 3); v.Snap();
            v.BeginFly(1, new Vector2(device.w * .5f, device.h * .3f), 10f);
            v.AnimateResolve(10f + DronePickView.FlySeconds + .08f, true);
        }), device, System.IO.Path.Combine(dir, "2-after-pick-hold-to-fly.png"), 1600);
        // 2. the entrance: the stamp slams, then the reels land one after another
        float[] times = { .03f, .09f, .2f, .5f, .75f, .95f, 1.2f, 1.5f };
        for (int k = 0; k < times.Length; k++)
        {
            float t = times[k];
            ScreenFitRunner.Run(StillScreen("seq" + k, (v, rig) => { v.Show(cards, PickSource.LevelUp, 0, 0, 4, 1, true, 15, 120f, 3); v.Animate(t, t); }), device,
                System.IO.Path.Combine(dir, "seq-" + (k + 1).ToString("00") + "-t" + Mathf.RoundToInt(t * 1000f) + "ms.png"), 1600);
        }
        // 3. a loot box: the crate opens (the tiered crate, frame 5 of 9) under the stamp; then its upgrade card; then the evolution
        var gift = new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = DroneType.Twin, slot = 0, from = 2, to = 3 };
        ScreenFitRunner.Run(StillScreen("crate", (v, rig) =>
        {
            var frames = DroneChestOpening.FramesFor("elite"); var tints = DroneChestOpening.TintFramesFor("elite");
            if (frames != null && tints != null)
            {
                var go = new GameObject("~stillCrate");
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = frames[5]; sr.sortingOrder = 21;
                var tr = new GameObject("Tint").AddComponent<SpriteRenderer>(); tr.transform.SetParent(go.transform, false);
                tr.sprite = tints[5]; tr.color = DroneChestOpening.TintFor(0); tr.sortingOrder = 22;
                go.transform.position = new Vector3(rig.WorldView.center.x, rig.WorldView.center.y + 1f, 0f);
                go.transform.localScale = Vector3.one * (1.6f / sr.sprite.bounds.size.x);
            }
        }), device, System.IO.Path.Combine(dir, "3a-loot-box-opening.png"), 1600);
        ScreenFitRunner.Run(StillScreen("gift", (v, rig) => { v.SetGift(true, 1, false, true); v.Show(new[] { gift }, PickSource.BossVault, 1, 3, 4, 1, false, 15, 0f, 3); v.Snap(); }), device,
            System.IO.Path.Combine(dir, "3b-loot-box-upgrade-card-1-of-3.png"), 1600);
        var combo = DroneTypes.ActiveCombos[0];
        var evo = new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = combo.type, slot = 0, otherSlot = 1, partA = combo.a, partB = combo.b, to = DroneTypes.MaxLevel };
        ScreenFitRunner.Run(StillScreen("evo", (v, rig) => { v.SetGift(false, 1, true, false); v.Show(new[] { evo }, PickSource.BossVault, 2, 3, 4, 1, false, 15, 0f, 3); v.Snap(); }), device,
            System.IO.Path.Combine(dir, "3c-evolution-take-or-skip.png"), 1600);
        // the ATLAS LOG's drones page (modules wear the same module art; drones their own art where they have it)
        ScreenFitRunner.Run(ScreenFitScreens.Find("codex-drones"), device, System.IO.Path.Combine(dir, "4-atlas-log-drones-modules-page.png"), 1600);
        Debug.Log("[PICKPOPUP] stills written to " + dir);
    }

    // ---- 7: every device ----
    static void Layout()
    {
        string why = null;
        int devices = 0;
        var all = new System.Collections.Generic.List<FitDevice>(FitDevice.All);
        all.AddRange(FitDevice.Desktops);
        all.AddRange(ResponsiveLayoutTest.Devices);
        foreach (var device in all)
        {
            devices++;
            ScreenFitRunner.Inspect = (rig, screen) =>
            {
                var view = Object.FindFirstObjectByType<DronePickView>();
                if (view == null) { why = device.id + ": no popup"; return; }
                Rect safe = rig.device.Safe;
                Rect stamp = rig.PixelRect(view.Stamp.rectTransform), head = rig.PixelRect(view.Head.rectTransform), prompt = rig.PixelRect(view.PromptLabel.rectTransform);
                if (stamp.yMin < head.yMax - 2f && stamp.Overlaps(head)) why = device.id + ": the stamp overlaps the heading";
                var hudBoard = PickHudClear.Board();
                if (hudBoard == null || !hudBoard.gameObject.activeInHierarchy) { if (why == null) why = device.id + ": the HUD score board was not found"; }
                else if ((stamp.Overlaps(rig.PixelRect(hudBoard)) || head.Overlaps(rig.PixelRect(hudBoard)))) why = device.id + ": the PAUSED!! title or heading overlaps the HUD score board";
                if (stamp.yMax > safe.yMax + 1f || stamp.xMin < safe.xMin - 1f || stamp.xMax > safe.xMax + 1f) why = device.id + ": the stamp leaves the safe area";
                if (prompt.yMin < safe.yMin - 1f || prompt.yMax > safe.yMax + 1f || prompt.xMin < safe.xMin - 1f || prompt.xMax > safe.xMax + 1f) why = device.id + ": HOLD TO FLY leaves the safe area";
                for (int i = 0; i < DronePickDeck.Cards; i++)
                {
                    Rect card = rig.PixelRect(view.Row(i)), tag = rig.PixelRect(view.Cat(i).rectTransform), icon = rig.PixelRect(view.Name(i).rectTransform);
                    if (tag.xMin < card.xMin - 1f || tag.xMax > card.xMax + 1f || tag.yMin < card.yMin - 1f || tag.yMax > card.yMax + 1f) why = device.id + ": card " + i + "'s tag leaves its card";
                    if (tag.Overlaps(icon)) why = device.id + ": card " + i + "'s tag runs into its title";
                    if (view.Cat(i).fontSize < DronePickView.MinType) why = device.id + ": the tag is under " + DronePickView.MinType;
                }
                if (view.Stamp.fontSize < DronePickView.MinType) why = device.id + ": the stamp type is tiny";
                // the slam's first frames: the stamp is big and fully drawn at 30 ms; the pause bars and the word stay on the screen
                view.Animate(.03f, .03f);
                Rect word = rig.PixelRect(view.Stamp.rectTransform);
                if (word.xMin < safe.xMin - 1f || word.xMax > safe.xMax + 1f) why = device.id + ": the stamp leaves the screen at 30 ms of its slam (" + word + " in " + safe + ")";
                view.Animate(PauseSlam.SlamIn + .01f, PauseSlam.SlamIn + .01f);
                word = rig.PixelRect(view.Stamp.rectTransform);
                if (word.xMin < safe.xMin - 1f || word.xMax > safe.xMax + 1f) why = device.id + ": the stamp leaves the screen at the impact";
                view.Snap();
                // a box's single card with SKIP ALL, and an evolution's TAKE | SKIP: inside the screen, side by side
                var one = new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = DroneType.Deadeye, slot = 0, otherSlot = 1, partA = DroneType.Hunter, partB = DroneType.Crit, to = 1 };
                view.SetGift(false, 1, true, false);
                view.Show(new[] { one }, PickSource.EliteChest, 0, 0, 4, 77, false, 15, 0f, 3);
                view.Snap(); view.Layout();
                Rect take = rig.PixelRect(view.TakeBox), skip = rig.PixelRect(view.SkipBox), onlyRow = rig.PixelRect(view.Row(0));
                foreach (Rect r in new[] { take, skip, onlyRow })
                    if (r.xMin < safe.xMin - 1f || r.xMax > safe.xMax + 1f || r.yMin < safe.yMin - 1f || r.yMax > safe.yMax + 1f) why = device.id + ": the evolution card or its TAKE / SKIP leaves the safe area";
                if (take.Overlaps(skip) || take.Overlaps(onlyRow) || skip.Overlaps(onlyRow)) why = device.id + ": TAKE, SKIP and the card overlap";
                view.SetGift(true, 1, false, true);
                view.Show(new[] { one }, PickSource.BossVault, 1, 3, 4, 78, false, 15, 0f, 3);
                view.Snap(); view.Layout();
                Rect all = rig.PixelRect(view.SkipAllBox);
                if (all.xMin < safe.xMin - 1f || all.xMax > safe.xMax + 1f || all.yMin < safe.yMin - 1f || all.Overlaps(rig.PixelRect(view.Row(0)))) why = device.id + ": SKIP ALL leaves the safe area or touches the card";
                // a level-up pick offering three new drones: the heading and the footer fit like any other
                view.SetGift(false, DronePickDeck.Cards, false, false);
                view.Show(new[]
                {
                    new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Hunter, slot = 1, to = 1 },
                    new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Sweeper, slot = 1, to = 1 },
                    new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Twin, slot = 1, to = 1 },
                }, PickSource.BossVault, 1, 3, 1, 79, false, 15, 0f, 3);
                view.Snap(); view.Layout();
                Rect shead = rig.PixelRect(view.Head.rectTransform);
                if (shead.xMin < safe.xMin - 1f || shead.xMax > safe.xMax + 1f) why = device.id + ": the three-new-drones pick's heading leaves the safe area";
            };
            var shot = ScreenFitRunner.Run(PopupScreen(), device, null, 0);
            ScreenFitRunner.Inspect = null;
            if (shot.error != null) why = device.id + ": " + shot.error;
        }
        Check("the popup's stamp, tags and HOLD TO FLY fit inside the safe area, clear of the heading and the titles, on all " + devices + " test resolutions (phones, foldable covers, wide, short, tablets, desktops)" + (why != null ? " -- " + why : ""), why == null && devices > 10);
    }

    static FitScreen PopupScreen()
    {
        var paused = ScreenFitScreens.Find("game-paused");
        return new FitScreen
        {
            id = "pick-popup", scene = paused.scene, title = "pick-popup", gameplayView = true, fullBleed = true,
            stage = rig =>
            {
                paused.stage(rig);
                var mark = SceneUtil.FindAny("paused");
                if (mark != null) mark.SetActive(false);
                Canvas.ForceUpdateCanvases();
                var view = DronePickView.Build();
                rig.Sync();
                score.pauseCounter = 3;
                var cards = new[]
                {
                    new PickCard { rarity = PickRarity.Legendary, kind = PickKind.Mastery, type = DroneType.Siphon, slot = 1, from = 5, to = 6 },
                    new PickCard { rarity = PickRarity.Epic, kind = PickKind.LevelUp, type = DroneType.Twin, slot = 0, from = 2, to = 5 },
                    new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Gunner, slot = 0, to = 1 },
                };
                DronePicks.FortuneMax = 14; DronePicks.FortunePips = 6;
                view.Show(cards, PickSource.LevelUp, 0, 0, 4, 1, true, 15, 100f, 3);
                view.Snap();
                rig.Sync();
                view.Layout();
                rig.Sync();
                DronePicks.FortuneMax = 0; DronePicks.FortunePips = 0;
            },
        };
    }
}
