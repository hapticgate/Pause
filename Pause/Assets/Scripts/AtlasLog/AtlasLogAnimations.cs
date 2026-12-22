using System.Collections.Generic;
using UnityEngine;

// One resolver per kind of atlas log entry, each reading the very loader and
// timing table the game itself animates that thing with -- so art dropped in
// through those loaders later (new enemy strips, boss sheets, atom frames,
// hull sheets) animates here with no atlas log work:
//
//   Enemy   EnemyArt.Frames + EnemyRoster idle/tell ticks (EnemyFlipbook's
//           loop); rocks turn or sway like AsteroidSpin
//   Mine    the same, through EnemyArt -> RailMineArt (dormant + waking
//           blink; the arming tell waking -> charging)
//   Boss    BossArt.Body idle 0..3 on BossArt.IdleTicks; tells: each drawn
//           pose's two frames, then the fire frame
//   Atom    PickupArt.Frames on PickupArt.IdleTicks; the green atom keeps its
//           original drawing and plays its light overlays on top
//   Ship    ShipHullArt stock sheet, idle drawings on ShipHullArt's tick
//           table; the spinners (Ninja, UFO) turn. The detail view cycles
//           through the hull's other colours (ShipSkins) as its "tell"
//   World   the world's sky tile, slowly panned inside the round mask
//   Portal  TeleportPortalSprites' 16 frames at Portal's 15 fps, turning
//   Log     static story art
//
// Built once per entry and cached (Sprite arrays included), so binding a
// card is a dictionary lookup and ticking it allocates nothing. A live entry (AtlasLogEntry.live) is the exception: its animation
// is made again whenever the entry's art moved on.
public static class AtlasLogAnimations
{
    public const float PortalFps = 15f;
    public const float PortalSpin = 40f;          // degrees / s (the in-game ring turns 90)
    public const float ShipSpin = 90f;            // degrees / s, a calm version of the 300 in flight
    public const float RockSpin = 24f;            // degrees / s (AsteroidSpin rolls 15-60)
    public const float WorldDriftPeriod = 28f;    // seconds per slow pan
    public const float WorldOverscan = 1.15f;
    public const float BossTellHoldTicks = 14f;   // the wound-up pose, before the fire frame

    static readonly Dictionary<AtlasLogEntry, AtlasLogAnimation> cache = new Dictionary<AtlasLogEntry, AtlasLogAnimation>();

    // The entry's animation (a static one if its loader has nothing to play).
    public static AtlasLogAnimation For(AtlasLogEntry e)
    {
        if (e == null) return null;
        AtlasLogAnimation a;
        var sprite = e.Sprite;   // once: a live entry reads its record on every call
        if (cache.TryGetValue(e, out a) && a != null && !a.Stale && (a.HasArt || sprite == null) && !(e.live && ShowsOther(a, sprite))) return a;
        a = Resolve(e);
        if (a == null || !a.HasArt) a = AtlasLogAnimation.Static(KindOf(e), sprite);
        cache[e] = a;
        return a;
    }

    // A live entry's art moved on (a newer last stand, another ship or colour): its kept animation shows the old drawing.
    static bool ShowsOther(AtlasLogAnimation a, Sprite current)
    {
        return !a.HasArt || a.idle[0] != current;
    }

    public static AtlasLogAnimKind KindOf(AtlasLogEntry e)
    {
        if (e == null) return AtlasLogAnimKind.Static;
        switch (e.category)
        {
            case AtlasLogCategory.Log: return AtlasLogAnimKind.Log;
            case AtlasLogCategory.Atoms: return AtlasLogAnimKind.Atom;
            case AtlasLogCategory.Ships: return AtlasLogAnimKind.Ship;
            case AtlasLogCategory.Worlds: return e.id == AtlasLogCatalogue.PortalId ? AtlasLogAnimKind.Portal : AtlasLogAnimKind.World;
        }
        if (BossCatalog.Find(e.id) != null) return AtlasLogAnimKind.Boss;
        if (EliteCatalog.FindByAtlasLogId(e.id) != null) return AtlasLogAnimKind.Enemy;
        var def = EnemyRoster.FindByAtlasLogId(e.id);
        if (def != null) return def.role == EnemyRole.Mine ? AtlasLogAnimKind.Mine : AtlasLogAnimKind.Enemy;
        return AtlasLogAnimKind.Static;
    }

    // Fresh from the loaders (no cache). Null when there is nothing to play.
    public static AtlasLogAnimation Resolve(AtlasLogEntry e)
    {
        switch (KindOf(e))
        {
            case AtlasLogAnimKind.Enemy:
            case AtlasLogAnimKind.Mine:
                var elite = EliteCatalog.FindByAtlasLogId(e.id);
                if (elite != null) return Elite(elite);
                return Enemy(EnemyRoster.FindByAtlasLogId(e.id));
            case AtlasLogAnimKind.Boss: return Boss(BossCatalog.Find(e.id));
            case AtlasLogAnimKind.Atom: return Atom(e);
            case AtlasLogAnimKind.Ship: return Ship(AtlasLogCatalogue.ShipIndex(e.id));
            case AtlasLogAnimKind.World: return World(AtlasLogCatalogue.WorldIndex(e.id));
            case AtlasLogAnimKind.Portal: return Portal();
            default: return Log(e);
        }
    }

    // ---- Enemies and rail mines: EnemyArt + EnemyFlipbook's timing ----

    const float MineStillHold = 1.6f;

    public static AtlasLogAnimation Enemy(EnemyDef def)
    {
        if (def == null) return null;
        var frames = EnemyArt.Frames(def);
        if (frames == null || frames.Length == 0) return null;

        // exactly the drawings and holds EnemyFlipbook loops 
        var ticks = EnemyRoster.FlipbookIdleTicks(def);
        int n = Mathf.Min(ticks.Length, Mathf.Min(EnemyRoster.TellFrame, frames.Length));
        var steps = new Sprite[n];
        var holds = new float[n];
        for (int i = 0; i < n; i++)
        {
            steps[i] = frames[i];
            holds[i] = ticks[Mathf.Min(i, ticks.Length - 1)] * EnemyFlipbook.TickSeconds;
        }
        var a = AtlasLogAnimation.Loop(def.role == EnemyRole.Mine ? AtlasLogAnimKind.Mine : AtlasLogAnimKind.Enemy, steps, holds);
        if (a == null) return null;

        if (frames.Length >= EnemyRoster.TellFrame + 2 && def.key != "space_chaser")   // the hound never tells
        {
            var tt = EnemyRoster.TellTicks(def.role);
            var tellFrames = new List<Sprite> { frames[EnemyRoster.TellFrame], frames[EnemyRoster.TellFrame + 1] };
            var tellHolds = new List<float> { tt[0] * EnemyFlipbook.TickSeconds, tt[Mathf.Min(1, tt.Length - 1)] * EnemyFlipbook.TickSeconds };
            // The Mirage Mine's tell ends on its own painted picture: the lens firing the yellow heat-lance.
            var still = AtlasLogCatalogue.StillArtFor(def.codexId);
            if (still != null) { tellFrames.Add(still); tellHolds.Add(MineStillHold); }
            a.AddTell(tellFrames.ToArray(), tellHolds.ToArray());
        }
        var mode = EnemyFlipbook.ModeFor(def.role);
        // Mines arm, aliens chomp and the chaser lunges in a loop; the others wind up once.
        a.tellRepeats = mode == EnemyFlipbook.TellMode.NearPlayer || mode == EnemyFlipbook.TellMode.Chasing ? 3 : 1;
        switch (def.role)
        {
            case EnemyRole.Rock: a.tellGap = new Vector2(3f, 7f); break;
            case EnemyRole.Big: a.tellGap = new Vector2(3f, 5.5f); break;
            default: a.tellGap = new Vector2(2.5f, 5f); break;
        }
        if (def.role == EnemyRole.Rock)
        {
            // AsteroidSpin: a floating chunk of ground rocks upright, the rest roll.
            if (def.floating)
            {
                a.swayDegrees = EnemyRoster.FloatSwayDegrees;
                a.swayPeriod = EnemyRoster.FloatSwayPeriod;
            }
            else a.spinDegreesPerSecond = RockSpin;
        }
        return a.Finish();
    }

    // ---- Elite ships: EliteArt's strip, EliteShip's idle timing ----

    public static AtlasLogAnimation Elite(EliteDef def)
    {
        if (def == null) return null;
        var frames = EliteArt.Frames(def);
        var cells = def.cells;
        if (frames == null || frames.Length < cells.Count) return null;
        // the def's cell map: the flight loop (or a weave through its banks)
        var loop = cells.AtlasLogLoop;
        var steps = new Sprite[loop.Length];
        var holds = new float[loop.Length];
        for (int i = 0; i < steps.Length; i++)
        {
            steps[i] = frames[loop[i]];
            holds[i] = cells.AtlasLogHold(i) * EliteArt.Tick;
        }
        var a = AtlasLogAnimation.Loop(AtlasLogAnimKind.Enemy, steps, holds);
        if (a == null) return null;
        // the tell then the action, as it attacks (no such cells: its launch)
        var beat = cells.AtlasLogTell;
        var tellSteps = new Sprite[beat.Length];
        var tellHolds = new float[beat.Length];
        for (int i = 0; i < beat.Length; i++)
        {
            tellSteps[i] = frames[beat[i]];
            tellHolds[i] = cells.tell >= 0 ? (i == 0 ? def.tellSeconds : Mathf.Max(.2f, def.actionSeconds)) : (i == beat.Length - 1 ? .5f : .25f);
        }
        a.AddTell(tellSteps, tellHolds);
        a.tellGap = new Vector2(2.5f, 4.5f);
        return a.Finish();
    }

    // ---- Bosses: BossArt's sheet and tick tables ----

    public static AtlasLogAnimation Boss(BossDef boss)
    {
        if (boss == null) return null;
        // BossActor's idle: the Space boss' six engine cells at 2 ticks, the rest four at IdleTicks
        int n = BossArt.IdleCount(boss);
        var idleTicks = BossArt.IdleTicksFor(boss);
        var steps = new Sprite[n];
        var holds = new float[n];
        for (int i = 0; i < n; i++)
        {
            steps[i] = BossArt.Body(boss, BossArt.IdleStart(boss) + i);
            holds[i] = idleTicks[Mathf.Min(i, idleTicks.Length - 1)] * BossArt.Tick;
        }
        var a = AtlasLogAnimation.Loop(AtlasLogAnimKind.Boss, steps, holds);
        if (a == null) return null;
        // Each drawn tell pose in turn: anticipation, the held wind-up, fire.
        for (int pose = 0; pose < 3; pose++)
            a.AddTell(new[] { BossArt.Body(boss, BossArt.TellFrame(boss, pose, 0f)), BossArt.Body(boss, BossArt.TellFrame(boss, pose, .5f)),
                              BossArt.Body(boss, BossArt.FireFrame(boss, pose)) },
                      new[] { BossArt.TellInTicks * BossArt.Tick, BossTellHoldTicks * BossArt.Tick, BossArt.FireTicks * BossArt.Tick });
        a.tellGap = new Vector2(3f, 5f);
        return a.Finish();
    }

    // ---- Atoms: PickupArt's idle flipbooks ----

    public static bool TryPickupKind(string id, out PickupKind kind)
    {
        switch (id)
        {
            case "drone_core_straight": kind = PickupKind.CoreStraight; return true;
            case "drone_core_alternating": kind = PickupKind.CoreAlternating; return true;
            case "drone_core_aimed": kind = PickupKind.CoreAimed; return true;
            case "boss_drone": kind = PickupKind.DroneRecruit; return true;
            case "atom_stardust": kind = PickupKind.DustSmall; return true;
            case "atom_medstar": kind = PickupKind.DustMedium; return true;
            case "atom_bigstar": kind = PickupKind.Dust; return true;
            case "atom_blue": kind = PickupKind.Shield; return true;
            case "atom_red": kind = PickupKind.Pause; return true;
            case "atom_green": kind = PickupKind.Heal; return true;
            case AtlasLogCatalogue.VioletAtomId: kind = PickupKind.Cooldown; return true;
            case AtlasLogCatalogue.MagnetAtomId: kind = PickupKind.Magnet; return true;
        }
        ShotAtom shot;
        if (AtlasLogCatalogue.TryShotAtom(id, out shot)) { kind = ShotAtoms.KindOf(shot); return true; }
        kind = PickupKind.Shield;
        return false;
    }

    static Sprite healBase;

    // A heart entry plays the layer's own idle flipbook (HeartArt), at the orbit's rate.
    public static AtlasLogAnimation HeartLoop(int layer)
    {
        var frames = HeartArt.Idle(layer);
        var holds = new float[frames.Length];
        for (int i = 0; i < holds.Length; i++) holds[i] = 1f / HeartArt.IdleFps;
        var a = AtlasLogAnimation.Loop(AtlasLogAnimKind.Atom, frames, holds);
        return a == null ? null : a.Finish();
    }

    public static AtlasLogAnimation Atom(AtlasLogEntry e)
    {
        PickupKind kind;
        int heartLayer = e == null ? -1 : HeartAtlasLog.LayerOf(e.id);
        if (heartLayer >= 0) return HeartLoop(heartLayer);
        if (e == null || !TryPickupKind(e.id, out kind)) return null;
        var ticks = PickupArt.IdleTicks(kind);
        var frames = PickupArt.Frames(PickupArt.IdleName(kind), ticks.Length);
        var holds = new float[ticks.Length];
        for (int i = 0; i < ticks.Length; i++) holds[i] = PickupArt.HoldSeconds(kind, ticks[i]);
        var a = AtlasLogAnimation.Loop(AtlasLogAnimKind.Atom, frames, holds);
        if (a == null) return null;
        if (kind == PickupKind.Heal)
        {
            // PickupFlipbook draws the green atom's loop as overlays on its
            // untouched original, cropped and sized as HealAtom spawns it.
            a.SetUnder(HealBase() ?? e.Sprite);
        }
        return a.Finish();
    }

    static Sprite HealBase()
    {
        if (healBase != null) return healBase;
        var tex = Resources.Load<Texture2D>("Pickups/heal_atom_green");
        if (tex == null) return null;
        healBase = Sprite.Create(tex, HealAtom.ArtRect(tex.width, tex.height), new Vector2(.5f, .5f), 180f, 0, SpriteMeshType.FullRect);
        healBase.name = "codex_heal_base";
        return healBase;
    }

    // ---- Ships: the stock hull sheet's idle loop ----

    public static AtlasLogAnimation Ship(int id)
    {
        if (id < 0 || !ShipHullArt.Has(id)) return null;
        // ShipHullArt's table, one step per run of ticks on the same drawing.
        var drawings = new List<int>();
        var loopHolds = new List<float>();
        IdleTable(drawings, loopHolds);
        var steps = new Sprite[drawings.Count];
        for (int i = 0; i < steps.Length; i++) steps[i] = ShipHullArt.Get(id, ShipSkins.Stock, 0, drawings[i]);
        var a = AtlasLogAnimation.Loop(AtlasLogAnimKind.Ship, steps, loopHolds.ToArray());
        if (a == null) return null;
        if (ShipExhaust.UsesWind(id)) a.spinDegreesPerSecond = ShipSpin;

        // Detail view: one "tell" that shows off every other colour in turn
        // (ShipSkins), each for ShipColourLoops idle loops, then back to stock.
        // Nothing is decoded here (this runs for every card of the SHIPS tab):
        // the colours are AtlasLogShipColours' small idle strips, brought in one
        // skin per step by the detail view's animator (a.warm) after the tap,
        // and the tell plays once they are all in.
        int colours = ShipSkins.CountFor(id) - 1;
        if (colours > 0)
        {
            var holds = new List<float>();
            for (int c = 0; c < colours * ShipColourLoops; c++) holds.AddRange(loopHolds);
            var table = drawings.ToArray();
            a.AddPendingTell(holds.ToArray(), () => ColourSteps(id, table));
            a.warm = () => AtlasLogShipColours.Warm(id);
            a.tellGap = ShipColourGap;
        }
        return a.Finish();
    }

    // Every colour's idle loops as drawings, in tell order; null while any
    // is still to be warmed.
    static Sprite[] ColourSteps(int id, int[] table)
    {
        if (!AtlasLogShipColours.Ready(id)) return null;
        int count = ShipSkins.CountFor(id);
        var steps = new Sprite[(count - 1) * ShipColourLoops * table.Length];
        int n = 0;
        for (int skin = 1; skin < count; skin++)
            for (int k = 0; k < ShipColourLoops; k++)
                foreach (int d in table)
                {
                    var s = AtlasLogShipColours.Drawing(id, skin, d);
                    if (s == null) return null;
                    steps[n++] = s;
                }
        return steps;
    }

    // How many idle loops each extra colour shows for in the detail view,
    // and the stock colour's stay between rounds.
    public const int ShipColourLoops = 2;
    public static readonly Vector2 ShipColourGap = new Vector2(1.5f, 2.5f);

    // One idle loop as held steps: the drawing of each step and its hold.
    static void IdleTable(List<int> drawings, List<float> holds)
    {
        int loop = ShipHullArt.IdleLoopTicks;
        int last = -1;
        for (int t = 0; t < loop; t++)
        {
            int drawing = ShipHullArt.IdleDrawingAt(t + .5f);
            if (drawing == last) { holds[holds.Count - 1] += 1f / ShipHullArt.TicksPerSecond; continue; }
            last = drawing;
            drawings.Add(drawing);
            holds.Add(1f / ShipHullArt.TicksPerSecond);
        }
    }

    // ---- Worlds: the sky tile, panned slowly in the round window ----

    static readonly Dictionary<int, Sprite> skies = new Dictionary<int, Sprite>();

    public static AtlasLogAnimation World(int index)
    {
        if (index < 0) return null;
        Sprite sky;
        if (!skies.TryGetValue(index, out sky) || sky == null)
        {
            var tex = SkyTexture(index);
            if (tex == null) return null;
            // a ground tile (Spire) is 4.5x taller than wide: pan inside its square window, not the whole strip
            var rect = new Rect(0, 0, tex.width, tex.height);
            if (index > 0 && index < BackdropCatalog.All.Length && AtlasLogCatalogue.ThumbIsGround(BackdropCatalog.All[index].world))
            {
                rect = AtlasLogCatalogue.WorldThumbRect(tex, BackdropCatalog.All[index].world);
            }
            sky = Sprite.Create(tex, rect, new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
            sky.name = "codex_sky_" + index;
            skies[index] = sky;
        }
        var a = AtlasLogAnimation.Loop(AtlasLogAnimKind.World, new[] { sky }, new[] { 1f });
        a.fit = AtlasLogAnimation.FitMode.Cover;
        a.driftPeriod = WorldDriftPeriod;
        a.overscan = WorldOverscan;
        return a.Finish();
    }

    // The same textures AtlasLogCatalogue crops for the static square.
    static Texture2D SkyTexture(int index)
    {
        if (index == 0) return AtlasLogCatalogue.SpaceSkyTexture();
        var specs = BackdropCatalog.All;
        if (index >= specs.Length) return null;
        return AtlasLogCatalogue.WorldThumbTexture(specs[index].world);   // variant 1 for worlds with variant sets (Spire: its ground)
    }

    // ---- The portal: its authored frames, as Portal plays them ----

    public static AtlasLogAnimation Portal()
    {
        int n = TeleportPortalSprites.FrameCount;
        var steps = new Sprite[n];
        var holds = new float[n];
        for (int i = 0; i < n; i++)
        {
            steps[i] = TeleportPortalSprites.FrameAt(i);
            holds[i] = 1f / PortalFps;
        }
        var a = AtlasLogAnimation.Loop(AtlasLogAnimKind.Portal, steps, holds);
        if (a == null) return null;
        a.spinDegreesPerSecond = PortalSpin;
        return a.Finish();
    }

    // ---- The Pilot's Log: one painted image each ----

    public static AtlasLogAnimation Log(AtlasLogEntry e)
    {
        return AtlasLogAnimation.Static(KindOf(e), e != null ? e.Sprite : null);
    }
}
