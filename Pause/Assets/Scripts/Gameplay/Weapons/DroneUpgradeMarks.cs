using UnityEngine;

// EVERY DRONE WEARS ITS OWN LEVEL (user, 2026-12-13), where the pilot is already looking: round the drone, in the world.
//
//   NOTCHES  A small arc UNDER the drone (ArcFrom..ArcTo degrees, the bottom 160 degrees: the muzzle and the shots leave from the top,
//            so the top stays open), cut into DroneSquad.MaxCoreLevel (4) notches. Lit notches = its core level (DroneUpgradeView.Notches),
//            the rest a faint EmptyAlpha ghost so "2 of 4" reads at a glance. Crisp pixel art: a 32 px arc, point-filtered, 3 px thick
//            with a 1 px INK keyline (reads on the bright worlds), white so the SpriteRenderer tints it the drone's MODE colour
//            (DroneSquad.Colour: STRAIGHT cyan, SWEEP amber, AIMED green).
//   BADGES   Its two biggest upgrades (DroneUpgradeView.TopUpgrades, never the shared RAPID) as the atoms' own coin art, small (BadgeShare of
//            the drone) on its upper shoulders (BadgeAngles), the biggest on the right.
//   GROWTH   The drone itself grows a little per core level (DroneUpgradeView.GrowthScale, applied by FloatieCompanion / UltimateGun); the
//            arc and the badges are sized off the drawn drone, so they grow with it.
//   FLASH    A catch (DroneCatchFx, when the flying upgrade lands) swells the arc FlashSwell for FlashSeconds and whitens it.
//
// Modest on purpose (user: "must not hide enemy shots; legible at phone size, never cluttered at 6 drones"): the arc is RingAlpha, the badges
// BadgeAlpha, both drawn in the drone's own sorting band (the arc under its body, the badges over it, under the hull round the back of the
// flow), far below every hostile shot (sorting 30+). Round the back of the flow they dim with the drone (DroneOrbit.Lit). Nothing is
// shown for a dormant / knocked-out drone, while the ship is dead or between worlds, or on the main drone while the ultimate slides it out.
// Not parented to the drones (they turn to aim; Ninja and UFO spin their whole hull): placed in world space every LateUpdate, after them.
[DefaultExecutionOrder(500)]
public sealed class DroneUpgradeMarks : MonoBehaviour
{
    public const float ArcFrom = 190f, ArcTo = 350f;  // degrees (0 = right, counter-clockwise): the bottom of the drone
    public const float NotchGap = 8f;                 // degrees between two notches
    public const int ArcPixels = 32;                  // the arc's drawing, px (its outer radius is half of it)
    public const int ArcThickness = 3;                // px of notch, inside a 1 px INK keyline
    public const float RingShare = 1.34f;             // the arc's diameter, x the drone's drawn size: just outside its body
    public const float BadgeShare = .34f;             // a badge's size, x the drone's drawn size
    public const float BadgeRadius = .62f;            // its centre's distance from the drone's, x the drone's drawn size
    public static readonly float[] BadgeAngles = { 35f, 145f };   // the biggest upgrade on the right shoulder, the next on the left
    public const float RingAlpha = .8f, EmptyAlpha = .3f, BadgeAlpha = .9f;
    public const float FlashSeconds = .5f, FlashSwell = .35f;
    // DUST LEVEL-UPS: the drone's CARD icon is its one badge (DroneTypes.Icon: the pick screen's art, so card and drone read as one),
    // a little bigger than a coin; a MASTERY drone wears a gold star at the bottom of its arc.
    public const float CardBadgeShare = .5f, StarShare = .42f;
    // ... and, since a drone can be drawn only a few pixels big (the Neon Comet's), never smaller than these on screen (world units),
    // with a soft AURA of its type's colour behind it (its card's colour, a mastery drone's gold) so every drone reads at phone size.
    public const float MinRingUnits = .36f, MinBadgeUnits = .2f, MinStarUnits = .14f, AuraUnits = .42f, AuraAlpha = .5f;

    public const string HolderName = "~DroneMarks";

    sealed class Mark
    {
        public GameObject root;
        public SpriteRenderer ring;
        public SpriteRenderer[] badges;
        public SpriteRenderer star, aura;
        public float flash;          // 1 -> 0 after a catch
        public int notches = -1, notchCount = -1;
        public bool shown;
        // the badges' choice, refreshed only when the build changes (ShotAtoms / DroneSquad versions), not every frame
        public int atomsVersion = -1, squadVersion = -1, buildVersion = -1, badgeCount;
        public readonly float[] fits = new float[DroneUpgradeView.MarkBadges];
    }

    FloatieBattery battery;
    GameObject holder;
    readonly Mark[] marks = new Mark[DroneSquad.Capacity];
    readonly ShotAtom[] topAtoms = new ShotAtom[DroneUpgradeView.MarkBadges];
    readonly int[] topLevels = new int[DroneUpgradeView.MarkBadges];

    public static DroneUpgradeMarks Current { get; private set; }

    public static DroneUpgradeMarks Attach(FloatieBattery battery)
    {
        if (battery == null) return null;
        var m = battery.GetComponent<DroneUpgradeMarks>();
        if (m == null) m = battery.gameObject.AddComponent<DroneUpgradeMarks>();
        m.battery = battery;
        Current = m;
        return m;
    }

    void OnEnable() { if (battery != null) Current = this; }
    void OnDisable() { Hide(); }
    void OnDestroy()
    {
        if (Current == this) Current = null;
        if (holder == null) return;
        if (Application.isPlaying) Destroy(holder); else DestroyImmediate(holder);
    }

    // ---- tests / the catch ----
    public bool Shown(int slot) { return slot >= 0 && slot < marks.Length && marks[slot] != null && marks[slot].shown; }
    public int ShownNotches(int slot) { return Shown(slot) ? marks[slot].notches : 0; }
    public SpriteRenderer Ring(int slot) { return slot >= 0 && slot < marks.Length && marks[slot] != null ? marks[slot].ring : null; }
    public SpriteRenderer Badge(int slot, int i) { return slot >= 0 && slot < marks.Length && marks[slot] != null ? marks[slot].badges[i] : null; }
    public float FlashOf(int slot) { return slot >= 0 && slot < marks.Length && marks[slot] != null ? marks[slot].flash : 0f; }

    // The upgrade landed on drone `slot`: its arc swells and whitens (FlashSeconds).
    public void Flash(int slot)
    {
        if (slot < 0 || slot >= marks.Length) return;
        if (marks[slot] == null) marks[slot] = Build(slot);
        marks[slot].flash = 1f;
    }

    void LateUpdate() { Step(Time.unscaledDeltaTime); }

    // One frame (public: edit-mode tests step it).
    public void Step(float dt)
    {
        if (battery == null) { battery = GetComponent<FloatieBattery>(); if (battery == null) return; }
        bool gone = battery.CurrentHold == FloatieBattery.Hold.Dead || battery.CurrentHold == FloatieBattery.Hold.Transition || startMenu.youAreInTutorial && !TutorialShows;
        for (int slot = 0; slot < marks.Length; slot++)
        {
            var sr = slot < battery.Count ? battery.DroneRenderer(slot) : null;
            bool want = !gone && sr != null && sr.enabled && sr.gameObject.activeInHierarchy && sr.sprite != null &&
                        DroneSquad.IsActive(slot) && !(slot == 0 && battery.MainDroneBusy) &&
                        !(DroneWave2.Active && DroneForms.OutOfFlow(slot));   // (a deployed sentry / orbiting blade: its body is hidden, so are its marks)
            if (!want)
            {
                if (marks[slot] != null && marks[slot].shown) { marks[slot].root.SetActive(false); marks[slot].shown = false; }
                continue;
            }
            if (marks[slot] == null) marks[slot] = Build(slot);
            Place(marks[slot], slot, sr, dt);
        }
    }

    // The tutorial never offers a core or a coin (DroneSquad.OfferStarter): its drones have no build to wear, the marks stay off there.
    public static bool TutorialShows;

    void Hide()
    {
        for (int i = 0; i < marks.Length; i++)
            if (marks[i] != null && marks[i].root != null) { marks[i].root.SetActive(false); marks[i].shown = false; }
    }

    Mark Build(int slot)
    {
        if (holder == null) holder = new GameObject(HolderName);
        var m = new Mark { root = new GameObject("Drone" + (slot + 1)) };
        m.root.transform.SetParent(holder.transform, false);
        m.ring = new GameObject("Notches", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        m.ring.transform.SetParent(m.root.transform, false);
        m.aura = new GameObject("Aura", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        m.aura.transform.SetParent(m.root.transform, false);
        m.aura.sprite = AuraSprite();
        m.aura.gameObject.SetActive(false);
        m.star = new GameObject("Mastery", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        m.star.transform.SetParent(m.root.transform, false);
        m.star.sprite = DroneLookFx.MasteryStar();
        m.star.gameObject.SetActive(false);
        m.badges = new SpriteRenderer[DroneUpgradeView.MarkBadges];
        for (int i = 0; i < m.badges.Length; i++)
        {
            m.badges[i] = new GameObject("Badge" + i, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            m.badges[i].transform.SetParent(m.root.transform, false);
        }
        m.root.SetActive(false);
        return m;
    }

    // The drawn drone's size, rotation-free: its sprite's larger side at its world scale.
    public static float DroneSize(SpriteRenderer sr)
    {
        if (sr == null || sr.sprite == null) return 0f;
        Vector3 s = sr.sprite.bounds.size, k = sr.transform.lossyScale;
        return Mathf.Max(Mathf.Abs(s.x * k.x), Mathf.Abs(s.y * k.y));
    }

    void Place(Mark m, int slot, SpriteRenderer sr, float dt)
    {
        if (!m.shown) { m.root.SetActive(true); m.shown = true; }
        float drawn = DroneSize(sr);
        bool looks = RunLevel.Active;
        // (with dust level-ups the marks keep a readable size round a tiny drawing; the old rules sized them off the drone alone)
        float size = looks ? Mathf.Max(drawn, MinRingUnits / RingShare) : drawn;
        Vector3 centre = sr.bounds.center;
        centre.z = sr.transform.position.z;
        m.root.transform.SetPositionAndRotation(centre, Quaternion.identity);
        m.flash = Mathf.Max(0f, m.flash - Mathf.Max(0f, dt) / FlashSeconds);
        float lit = FloatieBattery.Orbiting(slot) ? DroneOrbit.Lit(slot) : 1f;

        int notches = DroneUpgradeView.Notches(slot), count = DroneUpgradeView.NotchCount;
        if (notches != m.notches || count != m.notchCount) { m.notches = notches; m.notchCount = count; m.ring.sprite = ArcSprite(notches, count); }
        bool mastery = DroneUpgradeView.Mastery(slot);
        if (m.aura.gameObject.activeSelf != looks) m.aura.gameObject.SetActive(looks);
        if (looks)
        {
            Color ac = DroneUpgradeView.Tint(slot);
            float breathe = 1f + .08f * Mathf.Sin(Time.time * 4f + slot * 1.3f);
            float auraSize = Mathf.Max(drawn * 1.7f, AuraUnits) * breathe * (mastery ? 1.15f : 1f);
            m.aura.transform.localScale = Vector3.one * (auraSize / Mathf.Max(.0001f, m.aura.sprite.bounds.size.x));
            m.aura.color = new Color(ac.r * lit, ac.g * lit, ac.b * lit, AuraAlpha * Mathf.Lerp(.7f, 1f, lit));
            m.aura.sortingOrder = sr.sortingOrder - 2;
        }
        if (m.star.gameObject.activeSelf != mastery) m.star.gameObject.SetActive(mastery);
        float swell = 1f + FlashSwell * m.flash * m.flash;
        m.ring.transform.localScale = Vector3.one * (size * RingShare * swell);
        Color tint = Color.Lerp(DroneUpgradeView.Tint(slot), Color.white, m.flash * .7f);
        m.ring.color = new Color(tint.r * lit, tint.g * lit, tint.b * lit, Mathf.Lerp(RingAlpha, 1f, m.flash));
        m.ring.sortingOrder = sr.sortingOrder - 1;
        if (mastery)
        {
            float pulse = 1f + .12f * Mathf.Sin(Time.time * 6f + slot);
            m.star.transform.localPosition = new Vector3(0f, -size * RingShare * .5f * swell, 0f);
            float fit = Mathf.Max(.0001f, m.star.sprite.bounds.size.x);
            m.star.transform.localScale = Vector3.one * (Mathf.Max(size * StarShare, MinStarUnits) * pulse / fit);
            m.star.color = new Color(DroneLooks.MasteryGold.r * lit, DroneLooks.MasteryGold.g * lit, DroneLooks.MasteryGold.b * lit, 1f);
            m.star.sortingOrder = sr.sortingOrder + 1;
        }

        // which badges: only when the build changed (the sprites come from a per-atom cache, BadgeSprite)
        bool card = RunLevel.Active;
        if (m.atomsVersion != ShotAtoms.Version || m.squadVersion != DroneSquad.Version || m.buildVersion != (card ? DroneBuild.Version : -1))
        {
            m.atomsVersion = ShotAtoms.Version; m.squadVersion = DroneSquad.Version; m.buildVersion = card ? DroneBuild.Version : -1;
            if (card)
            {
                var cardType = DroneLooks.LookOf(slot);
                // a wave-2 type with a badge of its own (DroneForms draws it on the drone's chin) keeps that one: never two
                var icon = DroneWave2.Active && DroneTypes.IsWave2(cardType) && DroneWave2Art.Badge(cardType) != null ? null : CardSprite(cardType);
                m.badgeCount = icon != null ? 1 : 0;
                if (icon != null) { m.badges[0].sprite = icon; m.fits[0] = Mathf.Max(icon.bounds.size.x, icon.bounds.size.y); }
            }
            else
            m.badgeCount = DroneUpgradeView.TopUpgrades(slot, topAtoms, topLevels, DroneUpgradeView.MarkBadges);
            for (int i = 0; !card && i < m.badges.Length && i < m.badgeCount; i++)
            {
                var sprite = BadgeSprite(topAtoms[i]);
                m.badges[i].sprite = sprite;
                m.fits[i] = sprite != null ? Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y) : 1f;
            }
        }
        int n = m.badgeCount;
        for (int i = 0; i < m.badges.Length; i++)
        {
            var b = m.badges[i];
            bool on = i < n;
            if (b.gameObject.activeSelf != on) b.gameObject.SetActive(on);
            if (!on) continue;
            float a = BadgeAngles[i] * Mathf.Deg2Rad;
            b.transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (size * BadgeRadius * swell);
            float fit = m.fits[i];
            b.transform.localScale = Vector3.one * ((card ? Mathf.Max(size * CardBadgeShare, MinBadgeUnits) : size * BadgeShare) / Mathf.Max(.0001f, fit));
            b.color = new Color(lit, lit, lit, BadgeAlpha);
            b.sortingOrder = sr.sortingOrder + 1;
        }
    }

    // ---- art ----

    const int MaxArcNotches = DroneUpgradeView.MaxNotches > DroneSquad.MaxCoreLevel ? DroneUpgradeView.MaxNotches : DroneSquad.MaxCoreLevel;
    static readonly Sprite[] arcs = new Sprite[(MaxArcNotches + 1) * (MaxArcNotches + 1)];

    // The notch arc with `lit` of MaxCoreLevel notches lit (built once per count, kept for the session).
    public static Sprite ArcSprite(int lit) { return ArcSprite(lit, DroneSquad.MaxCoreLevel); }

    // `lit` of `count` notches (dust level-ups: 5).
    public static Sprite ArcSprite(int lit, int count)
    {
        count = Mathf.Clamp(count, 1, MaxArcNotches);
        lit = Mathf.Clamp(lit, 0, count);
        int k = count * (MaxArcNotches + 1) + lit;
        if (arcs[k] != null) return arcs[k];
        var px = ArcPixelsFor(lit, count);
        var tex = new Texture2D(ArcPixels, ArcPixels, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "drone_notches_" + lit + "_of_" + count };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        arcs[k] = Sprite.Create(tex, new Rect(0, 0, ArcPixels, ArcPixels), new Vector2(.5f, .5f), ArcPixels, 0, SpriteMeshType.FullRect);
        arcs[k].name = tex.name;
        return arcs[k];
    }

    // Which notch (0 .. MaxCoreLevel-1) an angle (degrees) falls in, or -1 in a gap / off the arc.
    public static int NotchAt(float degrees) { return NotchAt(degrees, DroneSquad.MaxCoreLevel); }

    public static int NotchAt(float degrees, int count)
    {
        float d = Mathf.Repeat(degrees, 360f);
        if (d < ArcFrom || d > ArcTo) return -1;
        float span = (ArcTo - ArcFrom - NotchGap * (count - 1)) / count;
        float u = d - ArcFrom;
        int k = Mathf.Min(count - 1, Mathf.FloorToInt(u / (span + NotchGap)));
        return u - k * (span + NotchGap) <= span ? k : -1;
    }

    // The arc's pixels: lit notches white, unlit ones white at EmptyAlpha, a 1 px INK keyline round each notch.
    public static Color32[] ArcPixelsFor(int lit) { return ArcPixelsFor(lit, DroneSquad.MaxCoreLevel); }

    public static Color32[] ArcPixelsFor(int lit, int count)
    {
        var px = new Color32[ArcPixels * ArcPixels];
        float c = (ArcPixels - 1) * .5f, outer = ArcPixels * .5f - 1f, inner = outer - ArcThickness;
        var ink = (Color32)AkiraPalette.WithAlpha(AkiraPalette.Ink, .75f);
        for (int y = 0; y < ArcPixels; y++)
            for (int x = 0; x < ArcPixels; x++)
            {
                float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy);
                int notch = NotchAt(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg, count);
                Color32 p = new Color32(0, 0, 0, 0);
                if (r >= inner && r <= outer)
                {
                    if (notch >= 0) p = notch < lit ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, (byte)Mathf.RoundToInt(EmptyAlpha * 255f));
                    else if (NotchAt(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + 3f, count) >= 0 || NotchAt(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg - 3f, count) >= 0) p = ink;   // the notch's ends
                }
                else if (r >= inner - 1f && r <= outer + 1f && notch >= 0 && notch < lit) p = ink;   // keyline along a lit notch
                px[y * ArcPixels + x] = p;
            }
        return px;
    }

    // The aura: a soft pixel disc, white (tinted), brightest in the middle, in hard steps like the game's glows.
    static Sprite aura;
    public static Sprite AuraSprite()
    {
        if (aura != null) return aura;
        const int n = 16;
        var px = new Color32[n * n];
        float c = (n - 1) * .5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (n * .5f);
                byte a = r < .45f ? (byte)150 : r < .7f ? (byte)95 : r < .92f ? (byte)45 : (byte)0;
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "drone_aura" };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        aura = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n, 0, SpriteMeshType.FullRect);
        aura.name = tex.name;
        return aura;
    }

    // A drone type's card icon (Resources/DronePicks), looked up once per type and kept.
    static Sprite[] cardArt = new Sprite[DroneTypes.Count];
    static bool[] cardLooked = new bool[DroneTypes.Count];
    public static Sprite CardSprite(DroneType t)
    {
        int i = (int)t;
        if (i <= 0) return null;
        if (i >= cardArt.Length) { System.Array.Resize(ref cardArt, i + 1); System.Array.Resize(ref cardLooked, i + 1); }
        if (!cardLooked[i]) { cardArt[i] = DroneTypes.Icon(t); cardLooked[i] = true; }
        return cardArt[i];
    }

    // An atom's badge: the first drawing of its coin (the strip and the pickups use the same art). Looked up once per atom
    // and kept (the lookup builds its art name, a string, every call).
    static readonly Sprite[] badgeArt = new Sprite[ShotAtomTuning.Count];
    static readonly bool[] badgeLooked = new bool[ShotAtomTuning.Count];
    public static Sprite BadgeSprite(ShotAtom atom)
    {
        int i = (int)atom;
        if (i < 0 || i >= badgeArt.Length) return LookUpBadge(atom);
        // (a kept sprite that was unloaded since is looked up again; art that is missing is not asked for every frame)
        if (badgeLooked[i] && (badgeArt[i] != null || ReferenceEquals(badgeArt[i], null))) return badgeArt[i];
        badgeArt[i] = LookUpBadge(atom);
        badgeLooked[i] = true;
        return badgeArt[i];
    }

    static Sprite LookUpBadge(ShotAtom atom)
    {
        var frames = PickupArt.Frames(PickupArt.IdleName(ShotAtoms.KindOf(atom)), PickupArt.ShotIdleTicks.Length);
        return frames != null && frames.Length > 0 ? frames[0] : null;
    }
}
