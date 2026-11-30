using UnityEngine;

// The cloud the ALTITUDE CHANGE punches through (AltitudeChange; docs/altitude-change.md): the world's own planetfall cloud
// decks (the approved soft painted entry decks, PlanetfallDef.deck / deckDark) rushing past the view -- their art grows as the
// ship drops through them (VeilZoomThrough) and their alpha swells to a peak at the middle of the move and away again -- and the
// planetfall's speed lines down the sides, faint while the ship is held down low.
//
// The veil is the art-quality cover of the move: the ground's scale changes fastest at the middle of the dive, exactly where
// the deck is thickest, so the eye never reads the ground being resampled. Drawn above every backdrop layer and the docks, under
// the weather and everything that plays (Order): it never hides a shot, an enemy or a pickup.
//
// Loaded when the warning comes up (async in play: the textures come in over the two seconds of warning), released when the
// pass is over. Stepped with the backdrop's scaled dt: a PAUSE holds it as a still frame.
public sealed class AltitudeVeil
{
    public const int Order = -20;   // > every backdrop layer (BackdropCatalog.BaseOrder -500 + 10 / layer) and DockPlanet (-100); < weather (-8)

    readonly PlanetfallDef def;
    ResourceRequest deckReq, darkReq, streakReq;
    Texture2D deckTex, darkTex, streakTex;
    Sprite deckSprite, darkSprite, streakSprite;
    Material deckMat, darkMat, streakLMat, streakRMat;
    Transform root;
    SpriteRenderer deck, dark, streakL, streakR;
    float deckScroll, darkScroll, streakScroll;
    bool built, broken;

    public float DeckAlpha { get; private set; }
    public float StreakAlpha { get; private set; }
    public bool Built => built;
    public Transform Root => root;
    public SpriteRenderer DeckRenderer => deck;

    AltitudeVeil(PlanetfallDef def) { this.def = def; }

    // The veil for a world (its planetfall's art); null for a world without one (Space).
    public static AltitudeVeil For(string world)
    {
        var def = DefOf(world);
        return def != null ? new AltitudeVeil(def) : null;
    }

    public static PlanetfallDef DefOf(string world)
    {
        foreach (var d in PlanetfallCatalog.All)
            if (d != null && d.world >= 0 && d.world < WorldManager.Worlds.Length && WorldManager.Worlds[d.world].displayName == world) return d;
        return null;
    }

    // Start loading (the warning is up).
    public void Prepare()
    {
        if (deckReq != null || deckTex != null || broken) return;
        if (Application.isPlaying)
        {
            deckReq = Resources.LoadAsync<Texture2D>(def.folder + def.deck);
            darkReq = Resources.LoadAsync<Texture2D>(def.folder + def.deckDark);
            streakReq = Resources.LoadAsync<Texture2D>(def.folder + def.streaks);
        }
        else
        {
            deckTex = Resources.Load<Texture2D>(def.folder + def.deck);
            darkTex = Resources.Load<Texture2D>(def.folder + def.deckDark);
            streakTex = Resources.Load<Texture2D>(def.folder + def.streaks);
        }
    }

    bool Ready()
    {
        if (built) return true;
        if (broken) return false;
        if (deckReq != null)
        {
            if (!deckReq.isDone || !darkReq.isDone || !streakReq.isDone) return false;
            deckTex = deckReq.asset as Texture2D; darkTex = darkReq.asset as Texture2D; streakTex = streakReq.asset as Texture2D;
            deckReq = darkReq = streakReq = null;
        }
        if (deckTex == null && darkTex == null && streakTex == null) { broken = true; return false; }
        Build();
        return built;
    }

    void Build()
    {
        var shader = WorldArtPreload.Load<Shader>(Planetfall.ShaderPath);
        if (shader == null) { broken = true; return; }
        root = new GameObject("~AltitudeVeil").transform;
        var wb = WorldBackdrop.Instance;
        if (wb != null) root.SetParent(wb.transform, false);
        darkSprite = Whole(darkTex); deckSprite = Whole(deckTex); streakSprite = Whole(streakTex);
        if (darkSprite != null) { darkMat = Planetfall.Layer(shader, false); dark = Planetfall.Part("DeepCloud", root, darkSprite, Order - 2, darkMat); }
        if (deckSprite != null) { deckMat = Planetfall.Layer(shader, false); deck = Planetfall.Part("Cloud", root, deckSprite, Order - 1, deckMat); }
        if (streakSprite != null)
        {
            streakLMat = Planetfall.Layer(shader, true); streakL = Planetfall.Part("StreaksL", root, streakSprite, Order, streakLMat);
            streakRMat = Planetfall.Layer(shader, true); streakR = Planetfall.Part("StreaksR", root, streakSprite, Order, streakRMat);
        }
        built = true;
    }

    static Sprite Whole(Texture2D tex)
    {
        if (tex == null) return null;
        var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), tex.width, 0, SpriteMeshType.FullRect);
        s.name = tex.name;
        return s;
    }

    // One frame. `centre` / half sizes: the view (the backdrop root follows the camera).
    public void Step(float dt, AltitudePass pass, Vector3 centre, float halfW, float halfH)
    {
        float p = pass.MoveProgress;
        float bell = pass.Moving ? Mathf.Pow(Mathf.Sin(Mathf.PI * p), 1.2f) : 0f;
        bool diving = pass.Phase == AltitudePhase.Dive;
        if (pass.Phase == AltitudePhase.Stall) bell *= .45f;   // the denied climb only brushes the clouds
        DeckAlpha = bell * (diving ? AltitudeTuning.VeilDivePeak : AltitudeTuning.VeilClimbPeak);
        StreakAlpha = pass.Moving ? Mathf.Max(bell * AltitudeTuning.StreakMovePeak, AltitudeTuning.StreakLowAlpha * pass.Depth)
                    : pass.Phase == AltitudePhase.Low ? AltitudeTuning.StreakLowAlpha : 0f;
        if (DeckAlpha <= .002f && StreakAlpha <= .002f && !built) return;
        if (!Ready()) return;

        float rush = 1f + 2f * bell;
        deckScroll += dt * Planetfall.DeckFlow * rush;
        darkScroll += dt * Planetfall.DarkDeckFlow * rush;
        streakScroll += dt * Planetfall.StreakFlow * (1f + pass.Depth);
        // the clouds grow as the ship drops through them (shrink again as it climbs back out over them)
        float through = diving ? AltitudePass.Blend(1f, AltitudeTuning.VeilZoomThrough, p)
                      : pass.Phase == AltitudePhase.Climb ? AltitudePass.Blend(AltitudeTuning.VeilZoomThrough, 1f, p) : 1f;
        float w = 2f * halfW * Planetfall.Overscan, h = 2f * halfH * Planetfall.Overscan;
        if (dark != null) Planetfall.Deck(dark, darkMat, darkTex, Planetfall.DarkDeckPixels * through, darkScroll, 0f, centre, w, h, DeckAlpha * .7f);
        if (deck != null) Planetfall.Deck(deck, deckMat, deckTex, Planetfall.DeckPixels * through, deckScroll, 0f, centre, w, h, DeckAlpha);
        float stripW = 2f * halfW * Planetfall.StreakShare;
        if (streakL != null) Planetfall.Streak(streakL, streakLMat, streakTex, def.cue, centre, halfW, -1f, stripW, h, streakScroll, StreakAlpha);
        if (streakR != null) Planetfall.Streak(streakR, streakRMat, streakTex, def.cue, centre, halfW, 1f, stripW, h, streakScroll, StreakAlpha);
    }

    // Everything back (the pass is over, the world changed, the scene went).
    public void Release()
    {
        if (root != null) BossUtil.Kill(root.gameObject);
        root = null;
        foreach (var m in new Object[] { deckMat, darkMat, streakLMat, streakRMat, deckSprite, darkSprite, streakSprite })
            if (m != null) BossUtil.Kill(m);
        deckMat = darkMat = streakLMat = streakRMat = null;
        deckSprite = darkSprite = streakSprite = null;
        if (Application.isPlaying)
            foreach (var t in new[] { deckTex, darkTex, streakTex })
                if (t != null) Resources.UnloadAsset(t);
        deckTex = darkTex = streakTex = null;
        deckReq = darkReq = streakReq = null;
        deck = dark = streakL = streakR = null;
        built = false;
    }
}
