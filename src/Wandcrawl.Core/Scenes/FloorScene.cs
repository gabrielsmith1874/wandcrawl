using System.Globalization;
using System.Runtime.InteropServices;
using Arch.Core;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The game as it plays: the Wizard crossing a Floor of generated Rooms joined by Passages, from the
/// start Room to the stairs down in the exit Room, down them in the Descent, then a Floor Cleared screen
/// and on to the next Floor with the Arrival, until the foot of the last Floor's stairs wins the run and
/// the Victory screen shows. Doors open as the Wizard comes up to them, and the Vents of its Rooms run on
/// their timers while their Cells lie in the Active Chunks. Every Room but the start and exit Rooms and the
/// Shop is guarded: entering it locks its Doors and its enemies spawn, and it opens when the last is slain. The
/// exit Room of a Floor with a Boss is the Boss Room: the Boss fights there alone, rising through its
/// Boss Intro while the Wizard is held (a confirm or a click skips to its landing), its Health bar shows
/// at the top of the screen, the music is at full Intensity, and the stairs lead down only once it is slain. The
/// run opens on the Spell Choice, which holds the world in a Standstill until the Wizard's Wand has its one
/// Starting Spell. The Wizard casts its Wand along the Aim, takes the Spells on the Floor's Pedestals into it, and edits it
/// on the Wand Editing Screen, which holds the world in a Standstill while it is open. When its Health
/// runs out the run is over, and the Game Over screen waits for the player to go back to the Hub. Slain enemies drop
/// Gold, which the Wizard keeps for the run and spends in the Shop of each Floor on its Spells and a Heart. The
/// camera follows the Wizard everywhere, leaning toward the pointer; a minimap in the
/// corner shows the Rooms discovered so far.
/// </summary>
public sealed class FloorScene : IPlayScene, IDisposable
{
    public const string Name = "floor";

    /// <summary>
    /// Ticks from going down the stairs to the next Floor, the Descent and then the Floor Cleared screen. The world
    /// holds still meanwhile, but this is no Standstill: the Descent's motes and mist move, as it is the scene's end.
    /// </summary>
    public const int ClearedTicks = 150;

    /// <summary>The Wizard's Health: five Hearts of two points each.</summary>
    public const int WizardHealth = 10;

    /// <summary>Ticks the Game Over screen shows before a press starts the next run.</summary>
    public const int GameOverTicks = 60;

    /// <summary>Cells the Wizard goes into a Room while the view turns to its Mood.</summary>
    public const int Settle = 48;

    /// <summary>Ticks of Hitstop when an enemy is slain, and when a blow knocks the Wizard.</summary>
    public const int KillHitstop = 3;

    public const int HurtHitstop = 6;

    /// <summary>The Mana the Wand gets back for each enemy slain.</summary>
    public const int ManaPerSlain = 10;

    /// <summary>Ticks of slow motion when a Room is cleared, the Time Scale climbing back to full from <see cref="ClearSlowPercent"/>.</summary>
    public const int ClearSlowTicks = 30;

    public const int ClearSlowPercent = 30;

    /// <summary>Ticks a Calamity's banner shows, from the Doors locking or its next wave coming.</summary>
    public const int CalamityTicks = 150;

    private const int FootstepTicks = 14;

    // How hard the view shakes when a Breakable breaks, in percent of the most trauma: a tap, under a hit's.
    private const int BreakShake = 8;

    // The music surges with the Wizard down to this many Hearts.
    private const int LowHearts = 2;

    // The Ambience: how loud water drips in a Passage; how often the fire near the Wizard is counted,
    // over what box round it, reading every how many rows; how near a brazier is heard, and how loud each is:
    // a Room's four corner braziers are a soft crackle, not a roar.
    private const int PassageDrips = 15;
    private const int CrackleTicks = 15;
    private const int HearWidth = 320;
    private const int HearHeight = 200;
    private const int HearRowStep = 4;
    private const int BrazierReach = 120;
    private const int BrazierCrackle = 6;

    // Cells below a Room's stairs, or where they would be, the Travel Map sets the Wizard down.
    private const int ArriveBelow = 12;

    // Ticks the view takes to let go of a Boss's Room once the Boss Intro ends.
    private const int HoldRelease = 60;

    // Chunks of the next Floor built per tick of the Floor Cleared screen: its Rooms and Passages are ready by the time it ends.
    private const int PreparePerTick = 4;

    private static readonly QueryDescription Flying = new QueryDescription().WithAll<Projectile>();

    private static readonly Rgba32 LockLight = new(220, 60, 60);
    private static readonly QueryDescription Shots = new QueryDescription().WithAll<Shot, Position>();
    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy>();
    private static readonly QueryDescription Bodies = new QueryDescription().WithAll<Enemy, Health>();
    private static readonly QueryDescription Lobs = new QueryDescription().WithAll<Lob>();
    private static readonly QueryDescription Breakables = new QueryDescription().WithAll<Breakable, Position>();
    private static readonly Weather Motes = Weather.Drizzle with { StreaksPerSquare = 0 };

    private readonly Run _run;
    private readonly FloorChunks _chunks;
    private readonly MaterialLayer _layer;
    private readonly Entity _wizard;
    private readonly WorldRenderer _renderer;
    private readonly StructureView _props;
    private readonly BreakableView _breakables;
    private readonly DoorView _doorView;
    private readonly StairsView _stairs;
    private readonly FloorView _view;
    private readonly Motion _motion = new();
    private readonly int[] _wizardSprites;
    private readonly int[] _wizardHitSprites;
    private readonly int _marker;
    private readonly List<Prop> _floorProps = [];

    // The foot of every brazier on the Floor, all lit, whose flames set enemies Burning and light Projectiles.
    private readonly List<(int X, int Y)> _braziers = [];

    // The Floor's Rooms that have Vents, in the order of its Rooms.
    private readonly List<RoomScript> _vented = [];

    // Presentation only: where Spells still wait on Pedestals, gathered for the minimap each frame.
    private readonly List<(int X, int Y)> _waiting = [];
    private readonly WandSystem _wand;
    private readonly ProjectileSystem _projectiles;
    private readonly WandView _wandView;
    private readonly FeelView _feel;
    private readonly WandHud _hud;
    private readonly UiArt _ui;
    private readonly LooseSpellSystem _loose;
    private readonly LooseSpellView _looseView;
    private readonly ShopSystem _shop;
    private readonly CoinSystem _coins;
    private readonly GoldView _goldView;
    private readonly WandEditor _editor = new();
    private readonly TravelMap _map = new();
    private readonly SpellChoice _choice;
    private readonly SpellChoiceView _choiceView;

    // The Starting Spells, in the order the Spell Choice's panels show them.
    private readonly SpellId[] _starting;
    private readonly WandEditorView _editorView;
    private readonly ShotSystem _shots;
    private readonly EnemySystem _enemies;
    private readonly LobSystem _lobs;
    private readonly HealthSystem _health;
    private readonly EncounterSystem _encounters;
    private readonly WizardSystem _walk;
    private readonly EnemyView _enemyView;
    private readonly HealthHud _hearts;
    private readonly Effects _effects;
    private long _ticks;
    private int _cleared;
    private int _over;
    private int _slain;
    private int _hitstop;

    // A dodge pressed during a Hitstop, kept for the first tick that moves the world again, so no press is lost (ADR 0006).
    private InputActions _dodge;
    private int _slow;

    // Presentation only: whether the last tick moved the world, and the last Tick Input, for a render without a pointer.
    private bool _advanced;
    private TickInput _input;

    // Presentation only: every Door's state before the latest tick, for its sound and its gate, and how loud fire crackles near the Wizard.
    private DoorState[] _doors = [];

    // Presentation only: the kind and ticks left of the Boss rising in the last frame drawn, or null.
    private (EnemyKind Kind, int Left)? _intro;

    // Presentation only: how firmly the view holds on a Boss's Room, out of 256, before the latest tick and
    // after it: in over a Boss Intro's lead, out a while after the Boss is gone, so it never jumps.
    private int _holdBefore;
    private int _hold;
    private int _crackle;
    private readonly Cell[] _heard = new Cell[HearWidth];

    // Presentation only: the Calamity whose banner shows, and the tick it struck or its next wave came.
    private (Calamity Calamity, long Tick)? _struck;

    // Presentation only: the tick the Wizard came onto the Floor, for its Arrival.
    private long _arrived;

    /// <param name="workers">Threads updating chunks; any count gives the same result (ADR 0002).</param>
    /// <param name="deck">The keys of the Spells the Wizard's Wand holds, in Wand order; when null, the run opens on the Spell Choice.</param>
    /// <param name="depth">The Floor the run starts on, for tests; a run the shell plays starts on Floor 1.</param>
    public FloorScene(ulong seed, Content content, SpriteAtlas? atlas = null, int workers = MaterialLayerOptions.PlayWorkers, IReadOnlyList<string>? deck = null, int depth = 1)
    {
        atlas ??= PlaceholderAtlas.Create();
        _effects = new Effects(seed);
        _chunks = new FloorChunks(seed, content);
        _chunks.Prepare(depth, int.MaxValue);
        _layer = new MaterialLayer(
            seed,
            new MaterialLayerOptions
            {
                // Wide enough that the view, wherever the camera settles round the Wizard, lies inside.
                ActiveWidth = (2 * Framebuffer.WorldWidth) + (2 * ChunkCoord.Size),
                ActiveHeight = (2 * Framebuffer.WorldHeight) + (2 * ChunkCoord.Size),
                Workers = workers,
            },
            _chunks);
        _run = new Run(seed, content);
        _run.Register<Position>();
        _run.Register<Wizard>();
        _run.Register<Health>();
        _run.Register<Enemy>();
        _run.Register<Shot>();
        _run.Register<Lob>();
        _run.Register<Purse>();
        _wizard = _run.World.Create(default(Position), default(Wizard), new Health(WizardHealth, WizardHealth), new Purse(0));
        _walk = new WizardSystem(_wizard, _layer);
        _run.Add(_walk);
        _run.Register<Projectile>();
        _run.Register<LooseSpell>();
        _run.Register<Ware>();
        _run.Register<Coin>();
        _run.Register<Breakable>();
        var rng = _run.Stream("wand.wizard");
        _projectiles = new ProjectileSystem(_layer, _braziers);
        _wand = new WandSystem(_wizard, BaseSpells.Make(content, BaseSpells.StartingStats, deck ?? [], rng), _projectiles, _layer);
        _starting = [.. BaseSpells.StartingSpells.Select(key => BaseSpells.Find(content, key, SpellKind.Projectile))];
        _choice = new SpellChoice(_starting.Length, open: deck is null);
        _loose = new LooseSpellSystem(_wizard, _wand.Wand);
        _shop = new ShopSystem(_wizard, _wand.Wand);
        _coins = new CoinSystem(_wizard);
        _shots = new ShotSystem(_wizard, _layer);
        _lobs = new LobSystem(_wizard, _layer);
        _health = new HealthSystem(_wizard, _layer, _braziers);
        _enemies = new EnemySystem(_wizard, _layer, _run.Stream("enemies.brains"));
        _encounters = new EncounterSystem(_wizard, _layer, _run.Stream("enemies.encounters"), _enemies, _run.Stream("enemies.calamities"), _health);
        _run.Add(_wand);
        _run.Add(_projectiles);
        _run.Add(_loose);
        _run.Add(_shop);
        _run.Add(_enemies);
        _run.Add(_shots);
        _run.Add(_lobs);
        _run.Add(_health);
        _run.Add(_coins);
        _run.Add(_encounters);
        Enter(depth);

        _renderer = new WorldRenderer(atlas);
        _props = new StructureView(atlas);
        _breakables = new BreakableView(_props, _effects);
        _doorView = new DoorView(atlas, _effects);
        _stairs = new StairsView(atlas, _effects);
        var frames = SpriteNames.WizardPoses().ToList();
        _wizardSprites = [.. frames.Select(atlas.IndexOf)];
        _wizardHitSprites = [.. frames.Select(name => atlas.IndexOf(name + "-hit"))];
        _marker = atlas.IndexOf(SpriteNames.WizardMarker);
        _ui = new UiArt(atlas);
        _view = new FloorView(_ui, content.RoomKinds);
        _wandView = new WandView(atlas, content.Spells, _effects);
        _feel = new FeelView(_wandView);
        _hud = new WandHud(_ui, content.Spells);
        _looseView = new LooseSpellView(atlas, content.Spells);
        _goldView = new GoldView(_ui, content.Spells, content.WandUpgrades);
        _editorView = new WandEditorView(_ui, content.Spells);
        _choiceView = new SpellChoiceView(_ui, content.Spells);
        _enemyView = new EnemyView(atlas, content.Enemies, _effects);
        _hearts = new HealthHud(_ui);
    }

    public SoundCues Cues { get; } = new();

    public MusicMood Mood => new(Intensity, !_advanced)
    {
        Drips = Floor.Current >= 0 ? _run.Content.RoomKinds[Floor.Plan.Rooms[Floor.Current].Kind].Drips : PassageDrips,
        Crackle = _crackle,
    };

    // A Hitstop runs at full speed, so the last kill of a Room holds as long as any other before the slow motion starts.
    public TimeScale TimeScale => _slow > 0 && _hitstop == 0
        ? new(ClearSlowPercent + ((TimeScale.FullPercent - ClearSlowPercent) * (ClearSlowTicks - _slow) / ClearSlowTicks))
        : TimeScale.Normal;

    public Camera View { get; private set; }

    public Settings Settings { get; set; } = new();

    /// <summary>The Floor being played.</summary>
    public Floor Floor { get; private set; } = null!;

    public Position WizardPosition => _run.World.Get<Position>(_wizard);

    public MaterialLayer Layer => _layer;

    /// <summary>The Wizard's Health.</summary>
    public Health Health => _run.World.Get<Health>(_wizard);

    /// <summary>Whether the run is over: the Wizard's Health has run out and the Game Over screen shows, or the run is <see cref="Won"/>.</summary>
    public bool Over => _over > 0;

    /// <summary>Whether the Wizard reached the foot of the last Floor's exit stairs alive, and the Victory screen shows.</summary>
    public bool Won => _over > 0 && !Health.Dead;

    /// <summary>The Gold in the Wizard's Purse.</summary>
    public int Gold => _run.World.Get<Purse>(_wizard).Gold;

    /// <summary>Enemies slain this run.</summary>
    public int Slain => _slain;

    public string? NextScene { get; private set; }

    /// <summary>The Floor's Encounters.</summary>
    public EncounterSystem Encounters => _encounters;

    /// <summary>The Entities: the Wizard, the enemies, their Shots, the Projectiles, the Loose Spells, the Breakables, the Coins and the Shop's Wares.</summary>
    public World World => _run.World;

    /// <summary>The Wizard's Wand.</summary>
    public Wand Wand => _wand.Wand;

    public WandEditor Editor => _editor;

    public TravelMap Map => _map;

    public SpellChoice Choice => _choice;

    /// <summary>Whether the Wand Editing Screen, the Travel Map or the Spell Choice is open: each takes the pointer.</summary>
    public bool Editing => _editor.IsOpen || _map.IsOpen || _choice.IsOpen;

    public (int X, int Y) AimOrigin { get; private set; } = (Framebuffer.WorldWidth / 2, Framebuffer.WorldHeight / 2);

    /// <summary>Ticks left of the Descent and the Floor Cleared screen; 0 while playing.</summary>
    public int Cleared => _cleared;

    /// <summary>Lights queued for the last frame drawn.</summary>
    public int Lights => _renderer.Lights.LastCount;

    /// <summary>
    /// Whether the Wizard has Haste: in a Passage or a Room no longer guarded, with no enemy left
    /// anywhere, so going back over cleared ground is quick. Entering a guarded Room ends it at the Door.
    /// </summary>
    public bool Hasted => (Floor.Current < 0 || !Floor.IsGuarded(Floor.Current)) && _run.World.CountEntities(Enemies) == 0;

    /// <summary>Whether a Boss Intro plays: the Boss of the Room the Wizard is in is rising, and the Wizard is held.</summary>
    public bool Introducing => Boss() is { Enemy.Active: false };

    /// <summary>Whether the Wizard is in a Room whose enemies have spawned and are not all slain.</summary>
    private bool Fighting => Floor.Current >= 0 && Floor.IsGuarded(Floor.Current) && _encounters.HasSpawned(Floor.Current);

    /// <summary>How thick the fight is, 0 to 100: thicker with every enemy left, and with the Wizard down to two Hearts; full against a Boss once it has landed, and in a Room a Calamity struck.</summary>
    private int Intensity => !Fighting ? 0
        : Boss() is { } boss ? (boss.Enemy.Active || boss.Enemy.Timer <= BossIntro.Land ? 100 : 0)
        : _encounters.StruckBy(Floor.Current) is not null ? 100
        : Math.Min(100, 35 + (10 * _run.World.CountEntities(Enemies)) + (Health.Points <= LowHearts * HealthHud.PointsPerHeart ? 25 : 0));

    public void Step(long tick, in TickInput input)
    {
        _input = input;
        _motion.Capture(_run.World);
        if (_over > 0)
        {
            _advanced = false;
            _over = Math.Min(_over + 1, GameOverTicks);
            // A confirm that comes with a dodge is Space, mashed to blink in the fight just lost: only Enter, pad A or a click restarts.
            var asked = _over >= GameOverTicks && ((input.Has(InputActions.Confirm) && !input.Has(InputActions.Dodge)) || input.Has(InputActions.PointerPressed));
            NextScene = asked ? HubScene.Name : null;
            _ticks++;
            _feel.Step(_ticks, input, false);
            return;
        }

        if (_choice.IsOpen)
        {
            Choose(input);
            _advanced = false;
            _feel.Step(_ticks, input, false);
            return;
        }

        var introducing = Introducing;
        if (_cleared == 0 && !introducing && ((!_map.IsOpen && Edit(input)) || Travel(input)))
        {
            _advanced = false;
            _feel.Step(_ticks, input, false);
            return;
        }

        // A Hitstop holds the world as the editing screen does, but keeps drawing between ticks, so the view does not snap.
        if (_hitstop > 0)
        {
            _hitstop--;
            _dodge |= input.Actions & InputActions.Dodge;
            _feel.Step(_ticks, input, false);
            return;
        }

        if (_cleared > 0)
        {
            _advanced = false;
            if (ClearedTicks - _cleared < StairsView.DescentTicks)
            {
                _stairs.Mist(Floor.Plan.ShapeOf(Floor.Plan.Exit).Stairs);
                _effects.Step();
            }

            _chunks.Prepare(Floor.Depth + 1, PreparePerTick);
            if (--_cleared == 0)
            {
                Enter(Floor.Depth + 1);
            }

            _ticks++;
            _feel.Step(_ticks, input, false);
            return;
        }

        var stepped = input with { Actions = input.Actions | _dodge };
        _dodge = InputActions.None;
        if (introducing)
        {
            Skip(input);
            stepped = new TickInput(0, 0, input.PointerX, input.PointerY, InputActions.None, input.Aim);
        }

        var before = WizardPosition;
        var health = Health.Points;
        KeepDoors();
        _walk.Hasted = Hasted;
        _run.Step(_ticks++, stepped);
        var at = WizardPosition;
        _layer.SetFocus(at.CellX, at.CellY);
        foreach (var room in _vented)
        {
            room.RunVents(_layer, _ticks);
        }

        _layer.Step();
        Floor.Update(_layer, at.CellX, at.CellY);
        _advanced = true;
        _effects.Step();
        _wandView.Record(_run.World, _projectiles.Impacts, _wand.LastCast, WandSystem.Orb(at, stepped.Aim), stepped.Aim, _ticks, Settings.Flashes);
        _enemyView.Record(_run.World, _health.Events, _shots.Ends, _ticks, _lobs.Splashes);
        _breakables.Record(_projectiles.Broken);
        foreach (var (what, where, kind) in _enemies.Events)
        {
            if (what == EnemyEvent.Impact)
            {
                _enemyView.Slam(where, kind);
            }
            else if (what == EnemyEvent.Surfaced)
            {
                _enemyView.Erupt(where, kind);
            }
            else if (what == EnemyEvent.Vanished)
            {
                _enemyView.Puff(where, kind);
            }
        }

        _doorView.Step(Floor, _doors, _ticks);
        if (_stairs.Step(Floor, _ticks - _arrived, at.CellX, at.CellY))
        {
            _feel.Shake(40);
            Cues.Raise(SoundCue.FootstepHard);
        }

        var slain = _health.Events.Count(e => e.What == BodyEvent.Slain);
        _slain += slain;
        Reward(slain);
        var knocked = Health.Points < health && (Health.KnockX != 0 || Health.KnockY != 0);
        _hitstop = knocked ? HurtHitstop : slain > 0 ? KillHitstop : 0;
        _slow = _encounters.Cleared >= 0 ? ClearSlowTicks : Math.Max(0, _slow - 1);
        Feel(stepped, health);
        RaiseCues(before, health);
        if (_ticks % CrackleTicks == 0)
        {
            _crackle = Crackle();
        }

        _holdBefore = _hold;
        _hold = Introducing ? Math.Min(256, _hold + (256 / BossIntro.Lead)) : Math.Max(0, _hold - (256 / HoldRelease));

        if (Health.Dead)
        {
            _over = 1;
            Cues.Raise(SoundCue.GameOver);
        }
        else if (Floor.Reached && Floor.Depth >= _run.Content.LastFloor)
        {
            (_over, _hitstop) = (1, 0);
            Cues.Raise(SoundCue.Clear);
        }
        else if (Floor.Reached)
        {
            // The Floor Cleared screen holds the world itself, so a kill on the same tick holds nothing more.
            (_cleared, _hitstop) = (ClearedTicks, 0);
            Cues.Raise(SoundCue.Blink);
        }
    }

    /// <summary>Draws the latest tick with the Reticle <see cref="WandView.ReticleReach"/> along the Aim, where a pad puts it, or the editing screen's pointer where the last Tick Input put it.</summary>
    public void Render(Framebuffer target)
    {
        DrawWorld(target, Motion.Full);
        var (x, y) = Editing ? (_input.PointerX, _input.PointerY) : IntMath.Around(AimOrigin.X, AimOrigin.Y, WandView.ReticleReach, _input.Aim);
        DrawOverlay(target, x, y);
    }

    public void Render(Framebuffer target, int pointerX, int pointerY)
    {
        DrawWorld(target, Motion.Full);
        DrawOverlay(target, pointerX, pointerY);
    }

    public void Present(Framebuffer target, int pointerX, int pointerY, int blend)
    {
        DrawWorld(target, _advanced ? blend : Motion.Full);
        MarkStill(target);
        DrawOverlay(target, pointerX, pointerY);
    }

    public void HashState(StateHasher hasher)
    {
        hasher.Add(_ticks);
        hasher.Add(_cleared);
        hasher.Add(_over);
        hasher.Add(_slain);
        hasher.Add(_hitstop);
        hasher.Add((int)_dodge);
        hasher.Add(_slow);
        Floor.AddTo(hasher);
        _encounters.AddTo(hasher);
        _run.HashState(hasher);
        _layer.HashState(hasher);
        Wand.AddTo(hasher);
        _editor.AddTo(hasher);
        _map.AddTo(hasher);
        _choice.AddTo(hasher);
    }

    public void DumpState(TextWriter writer)
    {
        var p = WizardPosition;
        var plan = Floor.Plan;
        var inv = CultureInfo.InvariantCulture;
        writer.WriteLine(string.Create(inv, $"floor: depth={Floor.Depth} seed={plan.Seed} rooms={plan.Rooms.Count} doors={plan.Doors.Count} start={plan.Start} exit={plan.Exit} shop={plan.Shop} current={Floor.Current} cleared={_cleared} over={_over} slain={_slain} hitstop={_hitstop} dodge={(int)_dodge} slow={_slow} ticks={_ticks}"));
        foreach (var room in plan.Rooms)
        {
            var doors = string.Join(' ', room.Doors.Select(d => string.Create(inv, $"{d}:{Floor.DoorAt(d).ToString().ToLowerInvariant()}->{plan.Beyond(d)}")));
            var enemies = string.Join(',', _encounters.Roster(room.Index).Select(k => _run.Content.Enemies[k].Id.Key));
            var calamity = _encounters.StruckBy(room.Index) is { } struck ? _run.Content.Calamities[struck].Id.Key : "-";
            writer.WriteLine(string.Create(inv, $"room {room.Index}: {_run.Content.RoomKinds[room.Kind].Id.Key} inside=({room.Inside.Left}, {room.Inside.Top})-({room.Inside.Right}, {room.Inside.Bottom}) discovered={Floor.IsDiscovered(room.Index)} guarded={Floor.IsGuarded(room.Index)} spawned={_encounters.HasSpawned(room.Index)} enemies={enemies} calamity={calamity} doors {doors}"));
        }

        var health = Health;
        writer.WriteLine(string.Create(inv, $"wizard: x={p.X} y={p.Y} health={health.Points}/{health.Max} grace={health.Grace} burning={health.Burning} gold={Gold}"));
        var wand = Wand;
        var places = string.Join(',', BaseSpells.Spell(_run.Content.Spells, wand));
        writer.WriteLine(string.Create(inv, $"wand: mana={wand.Mana}/{wand.MaxMana} wait={wand.Wait} recharging={wand.Recharging} places={places} deck={string.Join(',', wand.Deck)} discard={string.Join(',', wand.Discard)}"));
        writer.WriteLine(string.Create(inv, $"editor: open={_editor.IsOpen} highlight={_editor.Highlight} held={_editor.Held} refused={_editor.Refused.ToString().ToLowerInvariant()} refused-ticks={_editor.RefusedTicks}"));
        writer.WriteLine(string.Create(inv, $"choice: open={_choice.IsOpen} highlight={_choice.Highlight}"));
        writer.WriteLine(string.Create(inv, $"map: open={_map.IsOpen} highlight={_map.Highlight} refused-ticks={_map.RefusedTicks} hasted={Hasted}"));
        foreach (ref var chunk in _run.World.Query(LooseSpellSystem.Lying))
        {
            var spells = chunk.GetSpan<LooseSpell>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                writer.WriteLine(string.Create(inv, $"loose spell: {_run.Content.Spells[spells[i].Spell].Id.Key} x={positions[i].CellX} y={positions[i].CellY} pedestal={spells[i].OnPedestal} armed={spells[i].Armed}"));
            }
        }

        foreach (ref var chunk in _run.World.Query(Breakables))
        {
            var breakables = chunk.GetSpan<Breakable>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                writer.WriteLine(string.Create(inv, $"breakable: {breakables[i].Look.ToString().ToLowerInvariant()} x={positions[i].CellX} y={positions[i].CellY} spill={breakables[i].Spill.ToString().ToLowerInvariant()}"));
            }
        }

        _run.World.Query(ShopSystem.Stocked, (ref Ware ware, ref Position at) =>
            writer.WriteLine(string.Create(inv, $"ware: {(ware.Spell is { } spell ? _run.Content.Spells[spell].Id.Key : "-")} heal={ware.Heal} x={at.CellX} y={at.CellY} price={ware.Price}")));
        _run.World.Query(CoinSystem.Lying, (ref Coin coin, ref Position at) => writer.WriteLine(string.Create(inv, $"coin: {coin.Value} x={at.CellX} y={at.CellY}")));
        _run.DumpState(writer);
        _layer.DumpState(writer);
    }

    public void Dispose()
    {
        _run.Dispose();
        _layer.Dispose();
    }

    /// <summary>Starts Floor <paramref name="depth"/>, the Wizard in the middle of its start Room.</summary>
    private void Enter(int depth)
    {
        Floor = new Floor(_chunks.Plan(depth), depth);
        (_dodge, _hold, _holdBefore, _arrived, _struck) = (InputActions.None, 0, 0, _ticks, null);
        _chunks.Release(depth - 1);
        _run.World.Destroy(LooseSpellSystem.Lying);
        _run.World.Destroy(ShopSystem.Stocked);
        _run.World.Destroy(CoinSystem.Lying);
        _run.World.Destroy(Flying);
        _run.World.Destroy(Shots);
        _run.World.Destroy(Lobs);
        _run.World.Destroy(Breakables);
        _effects.Clear();
        foreach (var pedestal in Pedestal.Of(Floor.Plan, _run.Content.Spells))
        {
            LooseSpellSystem.Lay(_run.World, Position.FromCells(pedestal.X, pedestal.Y), pedestal.Spell, onPedestal: true);
        }

        foreach (var (wx, wy, ware) in Shop.Of(Floor.Plan, _run.Content.Spells, _run.Content.WandUpgrades, Wand.Stats))
        {
            ShopSystem.Lay(_run.World, Position.FromCells(wx, wy), ware);
        }

        _floorProps.Clear();
        _floorProps.AddRange(_chunks.Structures(depth).SelectMany(s => s.Props));
        _braziers.Clear();
        _braziers.AddRange(_floorProps.Where(p => p.Kind == PropKind.Brazier).Select(p => (p.X, p.Y)));
        foreach (var room in _chunks.Structures(depth).OfType<RoomScript>())
        {
            foreach (var (breakable, bx, by) in room.Breakables)
            {
                _run.World.Create(Position.FromCells(bx, by), breakable);
            }
        }

        _vented.Clear();
        _vented.AddRange(_chunks.Structures(depth).OfType<RoomScript>().Where(r => r.Vents.Count > 0));
        var (x, y) = Floor.Plan.ShapeOf(Floor.Plan.Start).Center;
        _layer.SetFocus(x, y);
        (x, y) = Body.NearestFit(_layer, x, y, WizardSystem.Radius);
        _run.World.Get<Position>(_wizard) = Position.FromCells(x, y);
        _run.World.Get<Health>(_wizard) = new Health(WizardHealth, WizardHealth);
        _encounters.Begin(Floor, _run.Content);
        Floor.Update(_layer, x, y);
    }

    /// <summary>
    /// On a confirm or a click, skips the Boss Intro to its Boss landing. A confirm that comes with a dodge
    /// is Space, pressed to blink as the Doors lock, so it never skips.
    /// </summary>
    private void Skip(in TickInput input)
    {
        if ((input.Has(InputActions.Confirm) && !input.Has(InputActions.Dodge)) || input.Has(InputActions.PointerPressed))
        {
            // One more tick than the landing: this tick's step counts it down onto the landing.
            _encounters.Hasten(_run.World, _run.Content, Floor.Current, BossIntro.Land + 1);
        }
    }

    /// <summary>Steps the Spell Choice, and puts the Starting Spell chosen into the Wizard's empty Wand.</summary>
    private void Choose(in TickInput input)
    {
        _choice.Step(input);
        if (_choice.Sound is { } sound)
        {
            Cues.Raise(sound);
        }

        if (_choice.Chosen >= 0)
        {
            Wand.Put(_starting[_choice.Chosen]);
        }
    }

    /// <summary>
    /// Steps the Wand Editing Screen, which refuses to open outside a Room or in a guarded one, and lays
    /// a Spell it dropped at the Wizard's feet. Returns whether the world holds still this tick: while
    /// the screen is open, and on the ticks it opens and closes.
    /// </summary>
    private bool Edit(in TickInput input)
    {
        var open = _editor.IsOpen;
        var room = Floor.Current;
        var refusal = room < 0 ? EditRefusal.NotInRoom : Floor.IsGuarded(room) ? EditRefusal.Enemies : EditRefusal.None;
        _editor.Step(input, Wand, refusal);
        foreach (var dropped in _editor.Dropped)
        {
            LooseSpellSystem.Lay(_run.World, WizardPosition, dropped, onPedestal: false);
        }

        if (_editor.Sound is { } sound)
        {
            Cues.Raise(sound);
        }

        return open || _editor.IsOpen;
    }

    /// <summary>
    /// Steps the Travel Map, which opens only where the Wizard has Haste, and takes the Wizard to the
    /// Room picked. Returns whether the world holds still this tick: while the map is open, and on the
    /// ticks it opens and closes.
    /// </summary>
    private bool Travel(in TickInput input)
    {
        var open = _map.IsOpen;
        _map.Step(input, Floor, Hasted);
        if (_map.Sound is { } sound)
        {
            Cues.Raise(sound);
        }

        if (_map.Chosen >= 0)
        {
            // Below the middle, so a traveler to the exit Room lands beside its stairs, not on them.
            var shape = Floor.Plan.ShapeOf(_map.Chosen);
            var (x, y) = (shape.Center.X, shape.Stairs.Bottom + ArriveBelow);
            _layer.SetFocus(x, y);
            (x, y) = Body.NearestFit(_layer, x, y, WizardSystem.Radius);
            _run.World.Get<Position>(_wizard) = Position.FromCells(x, y);
            _run.World.Get<Wizard>(_wizard).Velocity = (0, 0);
            Floor.Update(_layer, x, y);
        }

        return open || _map.IsOpen;
    }

    /// <summary>Tells the game feel what the tick did: a cast, what the Projectiles met and broke, what Burning took from enemies, the enemies slain and a hurt.</summary>
    private void Feel(in TickInput input, int health)
    {
        _feel.Advance(_ticks, input, _run.World.Get<Wizard>(_wizard), WizardPosition, _wand.LastCast, _projectiles.Impacts, Cues);
        foreach (var (x, y, damage) in _health.Wounds)
        {
            _feel.Wounded(x, y, damage);
        }

        if (_projectiles.Broken.Count > 0)
        {
            _feel.Shake(BreakShake);
        }

        foreach (var (what, _, _, _) in _health.Events)
        {
            if (what == BodyEvent.Slain)
            {
                _feel.Slain();
            }
        }

        foreach (var (what, _, _) in _enemies.Events)
        {
            if (what == EnemyEvent.Impact)
            {
                _feel.Shake(50);
            }
        }

        if (Health.Points < health)
        {
            _feel.Hurt();
        }

        if (Boss() is { Enemy.Active: false } boss)
        {
            _feel.Shake(boss.Enemy.Timer == BossIntro.Land ? 80 : boss.Enemy.Timer == BossIntro.Roar ? 50 : 0);
        }
    }

    /// <summary>
    /// Gives the Wand back <see cref="ManaPerSlain"/> Mana for each of the <paramref name="slain"/> enemies slain this tick,
    /// and lays a Wand Upgrade with no Price where a Boss fell, drawn from the Floor's own stream among those that still
    /// change the Wand (ADR 0018).
    /// </summary>
    private void Reward(int slain)
    {
        Wand.Restore(slain * ManaPerSlain);
        foreach (var (what, x, y, kind) in _health.Events)
        {
            if (what == BodyEvent.Slain && kind is { } k && _run.Content.Enemies[k].IsBoss
                && Shop.Roll(_run.Content.WandUpgrades, Wand.Stats, Rng.Stream(Floor.Plan.Seed, "floor.boss-upgrade")) is { } upgrade)
            {
                ShopSystem.Lay(_run.World, Position.FromCells(x, y), new Ware(null, 0, 0) { Upgrade = upgrade });
            }
        }
    }

    private void RaiseCues(Position before, int health)
    {
        var wizard = WizardPosition;
        if (Health.Points < health)
        {
            Cues.Raise(SoundCue.Hurt);
        }

        if (_encounters.Spawned >= 0)
        {
            Cues.Raise(SoundCue.Lock);
            Cues.Raise(SoundCue.Spawn);
        }

        if (_encounters.Surged >= 0)
        {
            Cues.Raise(SoundCue.Spawn);
        }

        var room = _encounters.Spawned >= 0 ? _encounters.Spawned : _encounters.Surged;
        if (room >= 0 && _encounters.StruckBy(room) is { } struck)
        {
            _struck = (_run.Content.Calamities[struck], _ticks);
            Cues.Raise(_struck.Value.Calamity.Cue);
        }

        if (_encounters.Cleared >= 0)
        {
            // The banner goes with the fight.
            _struck = null;
            Cues.Raise(SoundCue.Clear);
        }

        if (Boss() is { Enemy.Active: false } boss)
        {
            var at = _run.World.Get<Position>(boss.Entity);
            var cue = boss.Enemy.Timer == BossIntro.Land ? SoundCue.BossLand : boss.Enemy.Timer == BossIntro.Roar ? boss.Kind.WindupCue : null;
            if (cue is { } heard)
            {
                Cues.Raise(heard, at.CellX - wizard.CellX, at.CellY - wizard.CellY);
            }
        }

        foreach (var (what, x, y, kind) in _health.Events)
        {
            var slain = kind is { } k ? _run.Content.Enemies[k].SlainCue : SoundCue.Slain;
            Cues.Raise(what switch { BodyEvent.Slain or BodyEvent.Downed => slain, BodyEvent.Ignited => SoundCue.Ignite, BodyEvent.Shocked => SoundCue.Zap, _ => SoundCue.Steam }, x - wizard.CellX, y - wizard.CellY);
        }

        foreach (var (what, at, id) in _enemies.Events)
        {
            var kind = _run.Content.Enemies[id];
            var cue = what switch
            {
                EnemyEvent.Fired => kind.FireCue,
                EnemyEvent.Windup => kind.WindupCue,
                EnemyEvent.Summoned => SoundCue.Spawn,
                EnemyEvent.Impact => SoundCue.Slam,
                EnemyEvent.Surfaced => SoundCue.BossLand,
                EnemyEvent.Vanished => SoundCue.Blink,
                _ => SoundCue.Spit,
            };
            if (cue is { } heard)
            {
                Cues.Raise(heard, at.CellX - wizard.CellX, at.CellY - wizard.CellY);
            }
        }

        foreach (var (x, y, material) in _lobs.Splashes)
        {
            // A Lob of Sparks is a bolt of lightning striking the floor.
            Cues.Raise(material == MaterialId.Spark ? SoundCue.Zap : SoundCue.Splat, x - wizard.CellX, y - wizard.CellY);
        }

        foreach (var (end, x, y) in _shots.Ends)
        {
            Cues.Raise(end == ShotEnd.Steam ? SoundCue.Steam : SoundCue.Splat, x - wizard.CellX, y - wizard.CellY);
        }

        // A Door between closed and locked moves no slab, so makes no sound.
        for (var i = 0; i < _doors.Length; i++)
        {
            var now = Floor.DoorAt(i);
            if (DoorView.Moves(_doors[i], now))
            {
                var (x, y) = Floor.Plan.Doors[i].Center;
                Cues.Raise(now == DoorState.Open ? SoundCue.DoorOpen : SoundCue.DoorShut, x - wizard.CellX, y - wizard.CellY);
            }
        }

        foreach (var reaction in _layer.Reactions)
        {
            if (MaterialCatalog.RuleFor(reaction.Active, reaction.Other) is { } rule && SoundCues.Of(rule, reaction.Other) is { } cue)
            {
                Cues.Raise(cue, reaction.X - wizard.CellX, reaction.Y - wizard.CellY);
            }
        }

        if (_wand.LastCast is { Projectiles.Count: > 0 })
        {
            Cues.Raise(SoundCue.Cast);
        }

        foreach (var impact in _projectiles.Impacts)
        {
            Cues.Raise(impact, _run.Content.Spells[impact.Spell], wizard.CellX, wizard.CellY);
        }

        foreach (var (_, x, y) in _projectiles.Broken)
        {
            Cues.Raise(SoundCue.Shatter, x - wizard.CellX, y - wizard.CellY);
        }

        if (_loose.Taken.Count > 0)
        {
            Cues.Raise(SoundCue.SpellFound);
        }

        if (_shop.Bought.Count > 0)
        {
            Cues.Raise(SoundCue.Buy);
        }
        else if (_shop.Refused)
        {
            Cues.Raise(SoundCue.Refused);
        }

        if (_coins.Collected > 0)
        {
            Cues.Raise(SoundCue.Coin);
        }

        if (wizard != before && _ticks % FootstepTicks == 0 && _layer.TryGetCell(wizard.CellX, wizard.CellY, out var underfoot))
        {
            Cues.Raise(SoundCues.Footstep(underfoot.Material));
        }
    }

    /// <summary>Keeps every Door's state before the tick, to hear which change.</summary>
    private void KeepDoors()
    {
        if (_doors.Length != Floor.Plan.Doors.Count)
        {
            _doors = new DoorState[Floor.Plan.Doors.Count];
        }

        for (var i = 0; i < _doors.Length; i++)
        {
            _doors[i] = Floor.DoorAt(i);
        }
    }

    /// <summary>How loud fire crackles near the Wizard, 0 to 100: the burning Cells round it, read a few rows apart, and the braziers in reach.</summary>
    private int Crackle()
    {
        var at = WizardPosition;
        var fire = 0;
        for (var y = at.CellY - (HearHeight / 2); y < at.CellY + (HearHeight / 2); y += HearRowStep)
        {
            _layer.CopyCells(at.CellX - (HearWidth / 2), y, HearWidth, 1, _heard);
            foreach (var cell in _heard)
            {
                fire += cell.Material == MaterialId.Fire ? 1 : 0;
            }
        }

        var braziers = 0;
        foreach (var prop in _floorProps)
        {
            braziers += prop.Kind == PropKind.Brazier && Math.Max(Math.Abs(prop.X - at.CellX), Math.Abs(prop.Y - at.CellY)) <= BrazierReach ? 1 : 0;
        }

        return Math.Min(100, (fire * HearRowStep / 8) + (BrazierCrackle * braziers));
    }

    /// <summary>Draws the world <paramref name="blend"/>/<see cref="Motion.Full"/> of the way from the tick before the latest to it, with the minimap and the Floor Cleared screen over it.</summary>
    private void DrawWorld(Framebuffer target, int blend)
    {
        var now = WizardPosition;
        var wizard = _motion.At(_wizard, now, blend);
        _intro = Boss() is { Enemy.Active: false } rising ? (rising.Kind, rising.Enemy.Timer) : null;
        var shown = _intro is var (kind, left) ? BossIntro.Shown(kind.RiseTicks, left, blend) : 0;
        var hold = _advanced ? _holdBefore + ((_hold - _holdBefore) * blend / Motion.Full) : _hold;
        var leaned = _feel.Lean(CameraOn(wizard, target.Width, target.Height, hold), blend);
        var camera = _feel.Shaken(leaned, blend, Settings.ShakePercent);

        _renderer.Begin(target, camera, _layer);
        _renderer.Lights.Field.Roofed = true;
        _renderer.Lights.Detail = Settings.Lighting;
        _props.Queue(_renderer, camera, target.Width, target.Height, _floorProps, lit: true, _ticks, _layer);
        _breakables.Queue(_renderer, camera, target.Width, target.Height, _run.World, _ticks);
        _doorView.Queue(_renderer, Floor, camera, target.Width, target.Height, _ticks);
        _stairs.Queue(_renderer, Floor, camera, target.Width, target.Height, _ticks, _layer);
        QueueFloorLights(_renderer.Lights);

        var body = _run.World.Get<Wizard>(_wizard);
        var descent = _cleared > 0 ? ClearedTicks - _cleared : -1;
        var drop = StairsView.Drop(_ticks - _arrived);
        var stairs = Floor.Plan.ShapeOf(Floor.Plan.Exit).Stairs;
        if (descent >= 0 && descent < StairsView.WalkTicks)
        {
            // Down the steps and out of sight under the front rim.
            var (x, y) = StairsView.Walked(descent, wizard.CellX, wizard.CellY, stairs);
            var (sprite, flip) = FeelView.Pose(TickInput.Idle with { MoveY = 1 }, body, _ticks, still: false);
            _renderer.Sprites.Add(_wizardSprites[sprite], x, y, SpriteLayer.Standing, flip, clip: stairs.Bottom + 1);
        }
        else if (descent < 0 && !body.Vanished && drop > 0)
        {
            // Held with the view, as the Wizard always is, its shadow on the ground where it will land.
            var (sprite, _) = FeelView.Pose(_run.Input, body, _ticks, still: true);
            _renderer.Sprites.AddWithWizard(_wizardSprites[sprite], wizard.CellX, wizard.CellY, drop);
        }
        else if (descent < 0 && !body.Vanished)
        {
            var (sprite, flip) = FeelView.Pose(_run.Input, body, _ticks, still: _over > 0);
            var grace = Health.Grace;
            var sprites = grace > 0 && grace / 4 % 2 == 1 ? _wizardHitSprites : _wizardSprites;
            var (rx, ry) = _feel.Recoil();
            _renderer.Sprites.AddWizard(sprites[sprite], wizard.CellX + rx, wizard.CellY + ry, flip, _marker, wizard.CellY - 2);
            _feel.QueueWand(_renderer, wizard, _run.Input.Aim, Settings.Flashes);
        }

        _feel.QueueSparks(_renderer.Lights, Settings.Flashes);
        AimOrigin = (leaned.ScreenX(wizard.CellX), leaned.ScreenY(wizard.CellY - Projectile.Height));
        _wandView.Queue(_renderer, _run.World, _motion, blend);
        _looseView.Queue(_renderer, _run.World, _ticks);
        _goldView.Queue(_renderer, _run.World, _ticks);
        _enemyView.Queue(_renderer, _run.World, _motion, blend, _ticks, wizard, Settings.Flashes);
        _feel.QueueLantern(_renderer.Lights, wizard, now, blend);
        if (Settings.Flashes)
        {
            _effects.QueueLights(_renderer.Lights, blend);
        }

        _renderer.Weather = Motes;
        _renderer.AmbientLight = MoodAt(wizard, hold);
        _renderer.Render(target, camera, _layer, weatherTime: (_ticks * Motion.Full) + blend);
        View = _advanced ? camera : camera with { SubX = 0, SubY = 0 };

        _looseView.DrawNames(target, View with { SubX = 0, SubY = 0 }, _run.World, now, Wand, _ticks);
        _goldView.DrawPrices(target, View with { SubX = 0, SubY = 0 }, _run.World, now, Wand, Health, Gold, _ticks);
        _enemyView.DrawOver(target, View with { SubX = 0, SubY = 0 }, _run.World, _motion, blend, _ticks, _wizard);
        _effects.Draw(target, View with { SubX = 0, SubY = 0 }, blend);
        _feel.DrawOver(target, View with { SubX = 0, SubY = 0 }, _run.World, _motion, blend, Settings.Flashes);
        if (_intro is var (boss, ticks))
        {
            _view.DrawIntro(target, boss.Name, boss.Epithet, boss.Telegraph, shown, BossIntro.TitleShown(ticks));
        }
        else
        {
            _view.HideIntro();
            if (!_map.IsOpen)
            {
                _view.DrawMinimap(target, Floor, wizard.CellX, wizard.CellY, Waiting());
            }

            _hearts.Draw(target, Health, Gold);
        }

        _view.HideCalamity();
        if (_struck is var (calamity, struck) && _intro is null && _cleared == 0 && _over == 0)
        {
            // In over a quarter second, held, and out over the last half second.
            var age = (int)Math.Min(_ticks - struck, CalamityTicks);
            var banner = Math.Clamp(Math.Min(age * 256 / 15, (CalamityTicks - age) * 256 / 30), 0, 256);
            if (banner > 0)
            {
                _view.DrawCalamity(target, calamity.Name, calamity.Epithet, calamity.Color, banner);
            }
        }

        // The Health bar fills over the last of a Boss Intro, as the bars slide out.
        var bar = _cleared == 0 && _over == 0 ? Boss() : null;
        var filled = bar is { Enemy.Active: false } ? (BossIntro.Outro - bar.Value.Enemy.Timer) * 256 / BossIntro.Outro : 256;
        if (bar is { } fighting && filled > 0)
        {
            _view.DrawBossBar(target, fighting.Kind.Name, fighting.Health.Points, fighting.Health.Max, filled);
        }
        else
        {
            _view.HideBossBar();
        }

        // The view closes on the well as the Wizard goes down, and opens on the Wizard coming onto a Floor.
        if (descent >= 0)
        {
            StairsView.CloseView(target, camera.ScreenX((stairs.Left + stairs.Right + 1) / 2), camera.ScreenY(stairs.Bottom - 2), StairsView.Closing(descent));
        }
        else if (!Editing)
        {
            StairsView.CloseView(target, camera.ScreenX(wizard.CellX), camera.ScreenY(wizard.CellY - Projectile.Height), StairsView.Opening(_ticks - _arrived));
        }

        if (descent >= StairsView.DescentTicks)
        {
            _view.DrawCleared(target, Floor.Depth);
        }
        else if (Won)
        {
            _view.DrawVictory(target, Floor.Depth, _slain, _over >= GameOverTicks);
        }
        else if (_over > 0)
        {
            _view.DrawGameOver(target, Floor.Depth, _slain, _over >= GameOverTicks);
        }
    }

    /// <summary>The Wand's corner and the Reticle at the pointer over the drawn world and the Floor's interface, or the Wand Editing Screen, or its refusal, or the Spell Choice.</summary>
    private void DrawOverlay(Framebuffer target, int pointerX, int pointerY)
    {
        if (_choice.IsOpen)
        {
            _choiceView.Draw(target, _choice, _starting, pointerX, pointerY);
            return;
        }

        // The Wizard's interface shows once the view has opened on the Arrival; a screen opened meanwhile shows at once.
        if (_cleared > 0 || _over > 0 || _intro is not null || (_ticks - _arrived < StairsView.OpenTicks && !Editing))
        {
            return;
        }

        if (_map.IsOpen)
        {
            var at = WizardPosition;
            _view.DrawTravelMap(target, Floor, _map, at.CellX, at.CellY, Waiting());
            _wandView.DrawReticle(target, _ui, pointerX, pointerY);
            return;
        }

        if (_map.RefusedTicks > 0)
        {
            UiDraw.Refusal(target, "NO TRAVEL WHILE ENEMIES REMAIN", _map.RefusedTicks);
        }

        if (!_editor.IsOpen)
        {
            _wandView.DrawReticle(target, _ui, pointerX, pointerY);
            _feel.DrawReticle(target, pointerX, pointerY, Wand);
            _hud.Draw(target, Wand);
        }

        _editorView.Draw(target, _editor, Wand, pointerX, pointerY);
    }

    /// <summary>Where Spells still wait on Pedestals, in a list kept between frames.</summary>
    private List<(int X, int Y)> Waiting()
    {
        _waiting.Clear();
        foreach (ref var chunk in _run.World.Query(LooseSpellSystem.Lying))
        {
            var spells = chunk.GetSpan<LooseSpell>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                if (spells[i].OnPedestal)
                {
                    _waiting.Add((positions[i].CellX, positions[i].CellY));
                }
            }
        }

        return _waiting;
    }

    /// <summary>The Boss fighting in the Room the Wizard is in, if any, rising or risen: its Entity, kind, state and Health.</summary>
    private (Entity Entity, EnemyKind Kind, Enemy Enemy, Health Health)? Boss()
    {
        var room = Floor.Current;
        if (room < 0 || !Floor.IsGuarded(room))
        {
            return null;
        }

        foreach (ref var chunk in _run.World.Query(Bodies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var healths = chunk.GetSpan<Health>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var kind = _run.Content.Enemies[enemies[i].Kind];
                if (enemies[i].Room == room && kind.IsBoss && !healths[i].Dead)
                {
                    return (chunk.Entities[i], kind, enemies[i], healths[i]);
                }
            }
        }

        return null;
    }

    /// <summary>The glow over the exit stairs and a red glow at every locked Door, lights that stand still, so the Light Field bakes them.</summary>
    private void QueueFloorLights(LightList lights)
    {
        var plan = Floor.Plan;
        StairsView.QueueLights(lights, Floor);
        for (var i = 0; i < plan.Doors.Count; i++)
        {
            if (Floor.DoorAt(i) == DoorState.Locked)
            {
                // At the Door's mouth in its Room: from inside the slab, the stone would shade it all.
                var (dx, dy) = plan.ShapeOf(plan.Doors[i].Room).Way(plan.Doors[i]).Mouth;
                lights.Field.AddPoint(dx, dy, 28, LockLight, 180);
            }
        }
    }

    /// <summary>
    /// The camera for the Wizard drawn at <paramref name="wizard"/>: centered on it, so only the pointer's lean moves
    /// it from there. While a Boss rises it holds <paramref name="hold"/>/256 settled inside the Room (centered on the
    /// Room when the Room fits the view), for the Boss Intro.
    /// </summary>
    private Camera CameraOn(Position wizard, int width, int height, int hold)
    {
        var (x, y) = ((long)wizard.X - (width / 2 * Position.SubCells), (long)wizard.Y - (height / 2 * Position.SubCells));
        var room = Floor.Plan.RoomAt(wizard.CellX, wizard.CellY);
        if (room >= 0 && hold > 0)
        {
            var bounds = Floor.Plan.Rooms[room].Bounds;
            x += (Keep(x, bounds.Left, bounds.Right, width) - x) * hold / 256;
            y += (Keep(y, bounds.Top, bounds.Bottom, height) - y) * hold / 256;
        }

        return new Camera((int)(x >> Position.SubCellShift), (int)(y >> Position.SubCellShift), (int)(x & (Position.SubCells - 1)), (int)(y & (Position.SubCells - 1)));
    }

    /// <summary>The Room the Wizard drawn at <paramref name="wizard"/> stands in (-1 in a Passage), and how far the view has turned to its Mood, out of <see cref="Motion.Full"/>, over its first <see cref="Settle"/> Cells.</summary>
    private (int Room, int Settle) SettledIn(Position wizard, int hold)
    {
        var room = Floor.Plan.RoomAt(wizard.CellX, wizard.CellY);
        if (room < 0)
        {
            return (room, 0);
        }

        var inside = Floor.Plan.Rooms[room].Inside;
        var depth = Math.Min(Math.Min(wizard.CellX - inside.Left, inside.Right - wizard.CellX), Math.Min(wizard.CellY - inside.Top, inside.Bottom - wizard.CellY));
        return (room, Math.Max(hold * Motion.Full / 256, Math.Clamp(depth * Motion.Full / Settle, 0, Motion.Full)));
    }

    /// <summary>The ambient light for the Wizard drawn at <paramref name="wizard"/>: the dungeon's in a Passage, turning to its Room kind's mood as the view settles into the Room.</summary>
    private AmbientLight MoodAt(Position wizard, int hold)
    {
        var (room, settle) = SettledIn(wizard, hold);
        return room < 0 ? RoomKind.Dungeon : AmbientLight.Lerp(RoomKind.Dungeon, _run.Content.RoomKinds[Floor.Plan.Rooms[room].Kind].Mood, settle * 256 / Motion.Full);
    }

    /// <summary>The view's start on one axis, in sub-Cells, kept within the Room, or centering the Room when the view is wider than it.</summary>
    private static long Keep(long start, int low, int high, int view) =>
        high - low + 1 <= view
            ? (long)(((low + high + 1) / 2) - (view / 2)) * Position.SubCells
            : Math.Clamp(start, (long)low * Position.SubCells, (long)(high + 1 - view) * Position.SubCells);

    /// <summary>Marks each pixel's alpha: 255 where it stays still on screen (the Sprites marked still, such as the Wizard, and the minimap), 0 where it shifts with the world.</summary>
    private void MarkStill(Framebuffer target)
    {
        var pixels = MemoryMarshal.Cast<Rgba32, uint>(target.Pixels);
        var marks = _renderer.Drawn;
        var hud = _view.Hud;
        var bar = _view.BossBar;
        var (rows, title, banner) = (_view.IntroRows, _view.IntroTitle, _view.CalamityBanner);
        var hearts = HealthHud.Covers(WizardHealth);
        for (var y = 0; y < target.Height; y++)
        {
            for (int x = 0, i = y * target.Width; x < target.Width; x++, i++)
            {
                var still = (marks[i] & SpriteBatch.Still) != 0 || _cleared > 0 || _over > 0 || _choice.IsOpen || hud.Contains(x, y) || hearts.Contains(x, y) || bar.Contains(x, y) || y < rows || y >= target.Height - rows || title.Contains(x, y) || banner.Contains(x, y);
                pixels[i] = (pixels[i] & 0x00ffffffu) | (still ? 0xff000000u : 0u);
            }
        }
    }
}
