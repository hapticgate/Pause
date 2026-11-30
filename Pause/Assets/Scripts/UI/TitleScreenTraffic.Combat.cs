using UnityEngine;
using UnityEngine.UI;

// Home-screen traffic, part 2: ultimates, shoot-downs and crashes into the
// logo and the menu buttons.
//
// Ultimates. About one flight in seven (UltChance) lets its ship's main
// attack go once, at a random moment while it is well inside the screen: a
// short wind-up (it lines up on a ship on its own layer, a charge burst at
// the nose), then a cosmetic copy of its gameplay attack (ShipLoadoutTable:
// comet streaks, chain lightning, the fireball, the rail, javelins from
// above, the blowtorch cone, seeker eyes, the ricochet star, the gatling,
// the tractor beam, the feather fan, the shell disc, the ion laser's sweep,
// the frost nova's ring, two warden sentry turrets, the nuke -- no slow motion,
// Time.timeScale is never touched). Every drawing is the ship's own (WeaponArt shots,
// ShipFxArt attack loops and bursts, WeaponStyleTable colours), scaled to
// the layer; ShipFxArt.UltimateCell is the one table of which strip each part draws (the Arcane Eye's marks,
// the sentries' and chain spark's shots, the nuke's shockwave and mushroom), shared with gameplay's art. None of gameplay's attack runner, attack pools, target lists
// or hit routing is used: nothing here scores, unlocks, pays out, buzzes or
// needs a gameplay object. At most MaxUlts play at once.
//
// Shoot-downs. A shot only ever hits ships on its shooter's depth layer. A
// hit ship breaks into its wreck fragments (DeathCrash.CutFragments, the
// same Voronoi cut as the gameplay death, in the flight's skin) that spin
// on smoking arcs and slam into the side of the screen -- the home screen
// has no rails, so the screen edges are the walls -- with sparks, a flash
// and a crumple, then fade. At most MaxWrecks wrecks fly at once; past
// that a hit ship just pops (the old crash explosion).
//
// Logo and button crashes. Now and then (every PlungeInterval, or when a
// shot ship careens) a mid or front ship loses control, spins and dives
// into the PAUSE logo or one of the menu buttons: a short flash, ring and
// sparks on top of it, and the hull breaks into pieces that bounce off and
// fall away. The logo gives a small damped shake (TitleScreenTraffic.Logo.cs)
// and ends exactly where it was; it is never recoloured or resized, and
// every piece of the impact is gone within LogoFxMax seconds. A button's label
// gives a held cel wobble (CelPress-style poses) that ends at exactly its
// own scale; its RectTransform, Image, Button and raycast target are never
// touched, so it stays tappable throughout.
public partial class TitleScreenTraffic
{
    public const float UltChance = .15f;
    public const int MaxUlts = 2;
    public const float UltWindup = .32f;
    public const float UltSlow = .55f;
    public const int BoltPool = 24, FxPool = 14, PiecePool = 24, ParticlePool = 72, MaxWrecks = 3;
    public const float LogoFxMax = .6f;
    public const int PlungeSortBase = -1;      // hull at +3: over the logo (0), under the front band (10)
    public const int LogoFxSort = 6;
    public const float StrickenPlungeChance = .25f;

    [Tooltip("Seconds after a flight starts before its ultimate (if it has one) may go off.")]
    public Vector2 ultDelay = new Vector2(.8f, 3.2f);

    [Tooltip("Seconds between ships losing control into the logo or a button.")]
    public Vector2 plungeInterval = new Vector2(26f, 44f);

    // ---- stats, read by the tests
    public int Flights { get; private set; }
    public int UltsPlanned { get; private set; }
    public int UltsFired { get; private set; }
    public int UltsBlocked { get; private set; }
    public int PeakUlts { get; private set; }
    public int ShootDowns { get; private set; }
    public int CrossLayerKills { get; private set; }
    public int Wrecks { get; private set; }
    public int PeakWrecks { get; private set; }
    public int WallImpacts { get; private set; }
    public int WallImpactsOffEdge { get; private set; }
    public int Pops { get; private set; }
    public int Plunges { get; private set; }
    public int LogoCrashes { get; private set; }
    public int ButtonCrashes { get; private set; }
    public float LastLogoImpactAt { get; private set; } = -1f;
    public float LastButtonImpactAt { get; private set; } = -1f;
    public int LastButtonHit { get; private set; } = -1;
    public Vector2 LastImpactPoint { get; private set; }
    public readonly int[] AttacksFired = new int[System.Enum.GetValues(typeof(ShipAttack)).Length];

    // ------------------------------------------------------------- pools

    class Ult
    {
        public bool on, firing;
        public Flyer owner;
        public ShipLoadout l;
        public float t, next;
        public int fired, hops;
        public Vector2 point, vel;
        public Fx held, disc;
        public float angle;
        public readonly Flyer[] hit = new Flyer[8];
        public int hitCount;
        public readonly Vector2[] pts = new Vector2[8];   // mine spots, shove directions
        public readonly Fx[] marks = new Fx[4];             // the eye's marks, the mines
    }

    public enum BoltKind { Straight, Homing, Javelin }

    class Bolt
    {
        public SpriteRenderer body;
        public bool on;
        public BoltKind kind;
        public int ship;
        public Depth layer;
        public Flyer owner, target;
        public Vector2 pos, dir;
        public float speed, radius, size, age, travelled, range, burst, stopY, scale;
        public int hops, maxHops;
    }

    enum FxSource { Loop, Burst }

    class Fx
    {
        public SpriteRenderer sr;
        public bool on, loop;
        public FxSource src;
        public ShipFxArt.UltimatePart part;   // which strip of the ship's ultimate art it draws (ShipFxArt.UltimateCell)
        public int ship, frame;
        public int[] ticks;
        public float clock, life, along, angleOff;
        public Flyer follow;
        public Color tint;
    }

    class Piece
    {
        public SpriteRenderer sr;
        public bool on, landed, fall, main;
        public int group, side;
        public Depth layer;
        public int ship;
        public Vector2 start, control, target, vel;
        public float delay, dur, t, angle, spin, landedAt, emit, radius, life, gravity;
        public Vector3 baseScale;
    }

    class Particle
    {
        public SpriteRenderer sr;
        public bool on;
        public Vector2 pos, vel;
        public float age, life, size0, size1, angle, spin, gravity, drag;
        public Color tint;
    }

    struct MenuButton
    {
        public RectTransform rt;
        public Transform label;
        public Text text;
        public Vector3 labelScale;
        public Button button;
        public float wobbleT;
        public bool wobbling;
    }

    readonly Ult[] ults = new Ult[MaxUlts];
    readonly Bolt[] bolts = new Bolt[BoltPool];
    readonly Fx[] fxs = new Fx[FxPool];
    readonly Piece[] pieces = new Piece[PiecePool];
    readonly Particle[] particles = new Particle[ParticlePool];
    MenuButton[] buttons = new MenuButton[0];
    Canvas buttonCanvas;
    int nextParticle, wreckGroup;
    float nextPlungeAt;
    Flyer plunger;
    readonly Flyer[] picks = new Flyer[8];

    public int ButtonCount => buttons.Length;
    public RectTransform ButtonAt(int i) => buttons[i].rt;
    public bool ButtonWobbling(int i) => buttons[i].wobbling;
    public float NextPlungeAt { get => nextPlungeAt; set => nextPlungeAt = value; }
    public Flyer Plunger => plunger;

    public int ActiveUlts
    {
        get { int n = 0; for (int i = 0; i < MaxUlts; i++) if (ults[i].on) n++; return n; }
    }

    public int ActiveBolts
    {
        get { int n = 0; for (int i = 0; i < BoltPool; i++) if (bolts[i].on) n++; return n; }
    }

    public int ActiveWrecks
    {
        get
        {
            int n = 0;
            for (int i = 0; i < PiecePool; i++)
            {
                var p = pieces[i];
                if (!p.on || p.fall || !p.main) continue;
                n++;
            }
            return n;
        }
    }

    // Renderers the impacts draw over the logo with (tests: nothing of a
    // logo crash may linger on it).
    public int ImpactRenderersOn(Rect r)
    {
        int n = 0;
        for (int i = 0; i < PiecePool; i++)
            if (pieces[i].on && pieces[i].sr.sortingOrder > 0 && pieces[i].sr.sortingOrder < Depths[2].sortBase && Overlaps(r, pieces[i].sr.transform.position, 0f)) n++;
        for (int i = 0; i < ParticlePool; i++)
            if (particles[i].on && particles[i].sr.sortingOrder > 0 && particles[i].sr.sortingOrder < Depths[2].sortBase && Overlaps(r, particles[i].pos, 0f)) n++;
        for (int i = 0; i < fxCount; i++)
        {
            var book = fx[i];
            if (book == null || !book.Active) continue;
            var sr = book.GetComponent<SpriteRenderer>();
            if (sr.sortingOrder > 0 && sr.sortingOrder < Depths[2].sortBase && Overlaps(r, book.transform.position, 0f)) n++;
        }
        return n;
    }

    void BuildCombat()
    {
        for (int i = 0; i < MaxUlts; i++) ults[i] = new Ult();
        for (int i = 0; i < BoltPool; i++)
        {
            bolts[i] = new Bolt { body = Renderer("~bolt", null) };
        }
        for (int i = 0; i < FxPool; i++) fxs[i] = new Fx { sr = Renderer("~ultfx", null) };
        for (int i = 0; i < PiecePool; i++) pieces[i] = new Piece { sr = Renderer("~wreck", null) };
        for (int i = 0; i < ParticlePool; i++) particles[i] = new Particle { sr = Renderer("~spark", null) };
    }

    void FindButtons()
    {
        if (menuPanel == null) { buttons = new MenuButton[0]; return; }
        var canvas = menuPanel.GetComponentInParent<Canvas>();
        buttonCanvas = canvas != null ? canvas.rootCanvas : null;
        var found = menuPanel.GetComponentsInChildren<Button>(true);
        buttons = new MenuButton[found.Length];
        for (int i = 0; i < found.Length; i++)
        {
            var label = found[i].GetComponentInChildren<Text>(true);
            buttons[i] = new MenuButton
            {
                rt = found[i].transform as RectTransform,
                button = found[i],
                label = label != null ? label.transform : null,
                text = label,
                labelScale = label != null ? label.transform.localScale : Vector3.one,
            };
        }
    }

    // Material for a layer's effects (the back layer is hazed).
    Material LayerMaterial(Depth layer)
    {
        var spec = Depths[(int)layer];
        return spec.haze && hazeMaterial != null ? hazeMaterial : spriteMaterial;
    }

    int SortOrderOf(Flyer f)
    {
        if (f.state == State.Plunge) return PlungeSortBase;
        return Depths[(int)f.layer].sortBase + f.slot * SortSlots;
    }

    static Vector2 Dir(float radians) { return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)); }

    Vector2 Nose(Flyer f) { return f.pos + Dir(f.heading) * (ReferenceHull * f.scale * .5f); }

    // ----------------------------------------------------------- particles

    void Emit(int row, Vector2 pos, Vector2 vel, float life, float size0, float size1, float gravity, float spin, float drag,
              Color tint, int order, Depth layer)
    {
        int slot = -1;
        for (int n = 0; n < ParticlePool; n++)
        {
            int j = (nextParticle + n) % ParticlePool;
            if (!particles[j].on) { slot = j; break; }
        }
        if (slot < 0) slot = nextParticle;
        nextParticle = (slot + 1) % ParticlePool;
        var sprite = ShipDamageFx.Frame(row, Random.Range(0, 4));
        var q = particles[slot];
        if (sprite == null) return;
        q.on = true;
        q.pos = pos; q.vel = vel; q.age = 0f; q.life = life;
        q.size0 = size0; q.size1 = size1; q.gravity = gravity; q.spin = spin; q.drag = drag;
        q.angle = Random.Range(0f, 360f);
        q.tint = tint;
        q.sr.sprite = sprite;
        q.sr.sortingOrder = order;
        var mat = LayerMaterial(layer);
        if (mat != null) q.sr.sharedMaterial = mat;
        q.sr.color = tint;
        q.sr.enabled = true;
        var t = q.sr.transform;
        t.position = new Vector3(pos.x, pos.y, 0f);
        t.localScale = new Vector3(size0, size0, 1f);
    }

    void TickParticles(float dt)
    {
        for (int i = 0; i < ParticlePool; i++)
        {
            var q = particles[i];
            if (!q.on) continue;
            q.age += dt;
            if (q.age >= q.life) { q.on = false; q.sr.enabled = false; continue; }
            q.vel.y += q.gravity * dt;
            q.vel *= Mathf.Max(0f, 1f - q.drag * dt);
            q.pos += q.vel * dt;
            q.angle += q.spin * dt;
            float k = q.age / q.life;
            var t = q.sr.transform;
            t.position = new Vector3(q.pos.x, q.pos.y, 0f);
            t.rotation = Quaternion.Euler(0f, 0f, q.angle);
            float sz = Mathf.Lerp(q.size0, q.size1, k);
            t.localScale = new Vector3(sz, sz, 1f);
            var c = q.tint;
            c.a *= 1f - k * k;
            q.sr.color = c;
        }
    }

    void TickCombatFx(float dt)
    {
        TickBolts(dt);
        TickAttackFx(dt);
        TickPieces(dt);
        TickParticles(dt);
        TickWobbles(dt);
    }
}
