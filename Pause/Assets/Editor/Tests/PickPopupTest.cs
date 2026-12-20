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
            Layout();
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
        var fusion = new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = DroneType.Hyperdrive, slot = 1, otherSlot = 2, partA = DroneType.Overclock, partB = DroneType.Rapid, to = 5 };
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
        foreach (string key in new[] { "gunner", "sweeper", "hunter", "orbit_blade", "sentry", "nova_pulse", "missile_pod", "lance", "tesla_coil", "mine_layer", "magnet" })
            for (int l = 1; l <= 7; l++) drones &= Resources.Load<Sprite>(DronePickView.DroneArt + key + "_L" + l) != null;
        Check("the 11 drones each have their sprite at all seven levels", drones);
        foreach (string key in new[] { "twin", "pierce", "split", "ricochet", "arc", "rapid", "big_shot", "crit", "overclock", "siphon", "lucky_star", "time_shard", "echo", "frost_rounds", "burn", "gravity" })
            mods &= Resources.Load<Sprite>(DroneTypes.ChipRoot + key) != null && Resources.Load<Sprite>(DroneTypes.ChipRoot + key + "_locked") != null;
        Check("the 16 modules each have their square chip and its greyed (locked) twin", mods);
        foreach (string key in new[] { "deadeye", "buzzsaw_halo", "storm_crown", "cluster_swarm", "railgun", "glacier_pulse", "napalm_field", "chrono_loop", "hyperdrive", "recruit" }) evos &= Resources.Load<Sprite>(DronePickView.DroneArt + key) != null;
        Check("every fusion that is dealt without the removed drones, and the recruit, has its own sprite (generated in the 1.5 drone style)", evos);
        var sentry = new PickCard { rarity = PickRarity.Rare, kind = PickKind.LevelUp, type = DroneType.Sentry, slot = 0, from = 2, to = 4 };
        Check("a levelled drone shows the level's own sprite (the item's max level spread over the seven); a module its chip",
              DronePickView.IconFor(sentry) != null && DronePickView.IconFor(sentry).name == "sentry_L" + DroneTypes.ArtLevel(4) && DroneTypes.ArtLevel(1) == 1 && DroneTypes.ArtLevel(DroneTypes.MaxLevel) == 7 &&
              DronePickView.IconFor(twin).name == "twin");
        Check("every place resolves the same art through DroneTypes.IconPath: drones their sprite, fusions their evolution, modules their chip, only the art-less keep a stand-in",
              DroneTypes.IconPath(DroneType.Sentry) == "PickDrones/sentry_L1" && DroneTypes.IconPath(DroneType.Gunner) == "PickDrones/gunner_L1" && DroneTypes.IconPath(DroneType.Deadeye) == "PickDrones/deadeye" &&
              DroneTypes.IconPath(DroneType.Twin) == "PickChips/twin" && DroneTypes.IconPath(DroneType.FrostRounds) == "PickChips/frost_rounds" && DroneTypes.IconPath(DroneType.ShieldWarden) == "DronePicks/shield_warden" &&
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
        // the box opening: the stamp alone, over the world
        view.ShowStamp(PauseSlam.SlamIn + .02f);
        Check("a box opening slams PAUSED! over it: the stamp is up, no cards, no dim, no heading",
              view.StampOnly && view.Shown && view.Stamp.transform.parent.GetComponent<CanvasGroup>().alpha == 1f && view.Row(0).GetComponent<CanvasGroup>().alpha == 0f && view.Head.GetComponentInParent<CanvasGroup>().alpha == 0f);
        view.Show(cards, PickSource.EliteChest, 0, 0, 4, 2, true, 15, 100f, 3);
        Check("the cards that come out of the box take the stamp's place: heading back, nothing else slams", !view.StampOnly && view.Head.GetComponentInParent<CanvasGroup>().alpha == 1f);
        Object.DestroyImmediate(view.Ui.gameObject);
        string src = File.ReadAllText("Assets/Scripts/Gameplay/Progression/DronePickView.cs");
        Check("the opening's stamp is carried by the pick that follows (one slam, one sound per box)", src.Contains("if (!DronePicks.StampCarried)") && File.ReadAllText("Assets/Scripts/Gameplay/Progression/DronePicks.cs").Contains("StampedAt = DroneChestOpening.StampAt"));
    }

    // ---- 5c: the loot boxes' upgrade cards ----
    static void Boxes()
    {
        // the one table
        bool table = BoxGifts.ChestBase == 1 && BoxGifts.VaultBase == 3 && BoxGifts.TierBonus.Length == 4 && BoxGifts.TierBonus[0] == 0 && BoxGifts.TierBonus[1] == 1 && BoxGifts.TierBonus[2] == 2 && BoxGifts.TierBonus[3] == 3;
        foreach (PickSource src in new[] { PickSource.EliteChest, PickSource.BossVault })
            for (int t = 0; t < 4; t++) table &= BoxGifts.Count(src, (BoxTier)t) == (src == PickSource.BossVault ? 3 : 1) + t;
        Check("a normal box is 1 upgrade, a boss box 3; RARE +1, ELITE +2, LEGENDARY +3 on top, all from BoxGifts' one table", table);
        Check("the tier odds follow the table (a low roll is Normal, the top is Legendary)", BoxGifts.RollTier(0f) == BoxTier.Normal && BoxGifts.RollTier(.8f) == BoxTier.Rare && BoxGifts.RollTier(.95f) == BoxTier.Elite && BoxGifts.RollTier(.999f) == BoxTier.Legendary);

        // counts: a legendary vault is 6 cards, one at a time, each its own card; nothing costs a pause
        Open(31); DronePicks.Choose(0); DronePicks.BeginRun(); score.pauseCounter = 3;
        DronePicks.Roll = Seeded(32);
        int queued = BoxGifts.Queue(PickSource.BossVault, BoxTier.Legendary);
        Check("a LEGENDARY boss vault queues 3 + 3 = 6 cards", queued == 6 && DronePicks.PendingCount == 6);
        int seen = 0, offers = 0;
        bool oneEach = true, neverMaxed = true, indexed = true;
        while (DronePicks.PendingCount > 0 && seen < 12)
        {
            if (!DronePicks.OpenNext()) break;
            if (DronePicks.IsOffer) { offers++; if (offers % 2 == 1) DronePicks.AcceptOffer(); else DronePicks.SkipOffer(); continue; }
            seen++;
            var c = DronePicks.Cards[0];
            oneEach &= DronePicks.IsGift && DronePicks.Cards.Length == 1;
            indexed &= DronePicks.VaultIndex == seen && DronePicks.VaultOf == 6;
            neverMaxed &= c.kind != PickKind.Mastery && !(c.kind == PickKind.LevelUp && c.from >= DroneTypes.MaxLevel) && !(c.kind == PickKind.LevelUp && c.to != c.from + 1);
            DronePicks.CollectGift();
        }
        Check("the 6 upgrades open one at a time, each a single gift card (UPGRADE k / 6), never a maxed item, no pause spent (" + offers + " evolution offers on the way)",
              seen == 6 && oneEach && indexed && neverMaxed && DronePicks.Gifts == 6 && score.pauseCounter == 3);

        // never wasted: a maxed drone is never levelled; with room a new one is offered
        Open(33); DronePicks.Choose(0); DronePicks.BeginRun();
        DroneBuild.SetLevel(0, DroneTypes.MaxLevel);
        bool wasted = false;
        var roll = Seeded(34);
        for (int i = 0; i < 300; i++)
        {
            var c = DronePickDeck.GiftUpgrade(roll);
            wasted |= (c.kind == PickKind.LevelUp && c.slot == 0) || c.kind == PickKind.Mastery || c.kind == PickKind.Recruit || c.kind == PickKind.Combo || (c.kind == PickKind.LevelUp && c.from >= DroneTypes.MaxLevel);
        }
        Check("300 gifts: never a maxed item, never a mastery / recruit / fusion, always a level or a new one the squad can use (max level " + DroneTypes.MaxLevel + ")", !wasted);

        // SKIP ALL: the rest are handed over without the show
        Open(35); DronePicks.Choose(0); DronePicks.BeginRun(); score.pauseCounter = 3; DronePicks.Roll = Seeded(36);
        BoxGifts.Queue(PickSource.BossVault, BoxTier.Normal);
        DronePicks.OpenNext();
        int first = DronePicks.CollectGift(true);
        Check("SKIP ALL hands over the current card and the rest of the box (3 gifts), still no pause, and the world waits for the press",
              first == 1 && DronePicks.Gifts == 3 && !DronePicks.IsOpen && !DronePicks.NextIsGift && score.pauseCounter == 3 && DronePicks.WaitingForPress);

        // evolutions: TAKE merges, SKIP keeps the parts; the player decides, SKIP ALL never decides for them
        var combo = DroneTypes.ActiveCombos[0];
        foreach (bool take in new[] { true, false })
        {
            Open(37); DronePicks.Choose(0); DronePicks.BeginRun(); DroneBuild.BeginRun(); score.pauseCounter = 3;
            bool set = DroneBuild.SetType(0, combo.a, DroneTypes.ComboPartLevel - 1) && DroneBuild.SetType(1, combo.b, DroneTypes.ComboPartLevel);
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
            v.ShowStamp(.5f);
        }), device, System.IO.Path.Combine(dir, "3a-loot-box-opening-paused-stamp.png"), 1600);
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
                var one = new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = DroneType.Hyperdrive, slot = 0, otherSlot = 1, partA = DroneType.Overclock, partB = DroneType.Rapid, to = 5 };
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
                // the run's START PICK ("ARM YOUR DRONES  1 / 4", three new drones): the heading and the footer fit like a level-up's
                view.SetGift(false, DronePickDeck.Cards, false, false);
                view.Show(new[]
                {
                    new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Hunter, slot = 1, to = 1 },
                    new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Sweeper, slot = 1, to = 1 },
                    new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Twin, slot = 1, to = 1 },
                }, PickSource.RunStart, 1, 4, 1, 79, false, 15, 0f, 3);
                view.Snap(); view.Layout();
                Rect shead = rig.PixelRect(view.Head.rectTransform);
                if (shead.xMin < safe.xMin - 1f || shead.xMax > safe.xMax + 1f || view.Head.preferredWidth > shead.width + 2f) why = device.id + ": the start pick's heading leaves the safe area";
                // a box opening: the stamp alone, mid-slam, inside the screen as well
                view.ShowStamp(.03f);
                Rect oword = rig.PixelRect(view.Stamp.rectTransform);
                if (oword.xMin < safe.xMin - 1f || oword.xMax > safe.xMax + 1f) why = device.id + ": the opening's stamp leaves the screen (" + oword + ")";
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
