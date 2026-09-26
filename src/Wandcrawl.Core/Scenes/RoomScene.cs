using System.Globalization;
using System.Runtime.InteropServices;
using Arch.Core;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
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
/// The Wizard walking the hand-built test Room (<see cref="TestRoomScript"/>), lit by its braziers,
/// the oil set alight at its start and the Wizard's lantern, with the Materials acting all the while. The Wizard
/// casts its Wand along the Aim at Training Dummies. It stays for the goldens and the bench, and proves the
/// pipeline from input to lit frame end to end.
/// </summary>
public sealed class RoomScene : IPlayScene, IDisposable
{
    public const string Name = "room";

    private const int WalkTicks = 7;
    private const int IdleTicks = 36;
    private const int FootstepTicks = 14;
    private const int ChunkMargin = 2 * ChunkCoord.Size;

    // Indoors: a deep cool dark under the roof, so every flame reads as a pool of light.
    private static readonly AmbientLight Dungeon = AmbientLight.Even(new(96, 98, 132), new(196, 192, 220));
    private static readonly Rgba32 LanternLight = LightColors.Dimmed(LightColors.Lantern, 150);
    private static readonly Weather Motes = Weather.Drizzle with { StreaksPerSquare = 0 };

    /// <summary>Where the Training Dummies stand: east of the start, west by the pool, and past the oil.</summary>
    private static readonly (int X, int Y)[] DummySpots = [(64, -24), (-70, -2), (156, 18)];

    private readonly Run _run;
    private readonly MaterialLayer _layer;
    private readonly Entity _wizard;
    private readonly WorldRenderer _renderer;
    private readonly StructureView _props;
    private readonly Motion _motion = new();
    private readonly int[] _wizardSprites;
    private readonly int _marker;
    private readonly WandSystem _wand;
    private readonly ProjectileSystem _projectiles;
    private readonly WandView _wandView;
    private readonly FeelView _feel;
    private readonly WandHud _hud;
    private readonly UiArt _ui;
    private long _ticks;

    // Presentation only: whether the last tick moved the world.
    private bool _advanced;

    /// <param name="workers">Threads updating chunks; any count gives the same result (ADR 0002).</param>
    /// <param name="deck">The keys of the Spells the Wizard's Wand holds, in Wand order, in place of the starting Deck.</param>
    public RoomScene(ulong seed, Content content, SpriteAtlas? atlas = null, int workers = MaterialLayerOptions.PlayWorkers, IReadOnlyList<string>? deck = null)
    {
        atlas ??= PlaceholderAtlas.Create();
        var bounds = TestRoomScript.Bounds;
        _layer = new MaterialLayer(
            seed,
            new MaterialLayerOptions
            {
                ActiveWidth = bounds.Right - bounds.Left + 1 + (2 * ChunkMargin),
                ActiveHeight = bounds.Bottom - bounds.Top + 1 + (2 * ChunkMargin),
                Workers = workers,
            },
            new StructureLayout(new RockChunks(), [new TestRoomScript()]));
        _layer.SetFocus((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2);
        Ignite(TestRoomScript.Flame);
        _run = new Run(seed, content);
        _run.Register<Position>();
        _run.Register<Wizard>();
        var (x, y) = Body.NearestFit(_layer, TestRoomScript.Start.X, TestRoomScript.Start.Y, WizardSystem.Radius);
        _wizard = _run.World.Create(Position.FromCells(x, y), default(Wizard));
        _run.Add(new WizardSystem(_wizard, _layer));
        _run.Register<Projectile>();
        _run.Register<Dummy>();
        foreach (var (dx, dy) in DummySpots)
        {
            _run.World.Create(Position.FromCells(dx, dy), default(Dummy));
        }

        var rng = _run.Stream("wand.wizard");
        _wand = new WandSystem(_wizard, BaseSpells.Make(content, BaseSpells.StartingStats, deck ?? BaseSpells.StartingDeck, rng));
        _projectiles = new ProjectileSystem(_layer);
        _run.Add(_wand);
        _run.Add(_projectiles);

        _renderer = new WorldRenderer(atlas);
        _props = new StructureView(atlas);
        var frames = Enum.GetValues<WizardFacing>().SelectMany(facing =>
            Enumerable.Range(0, SpriteNames.WizardIdleFrames).Select(f => SpriteNames.Wizard(facing, false, f))
                .Concat(Enumerable.Range(0, SpriteNames.WizardWalkFrames).Select(f => SpriteNames.Wizard(facing, true, f))));
        _wizardSprites = [.. frames.Select(atlas.IndexOf)];
        _marker = atlas.IndexOf(SpriteNames.WizardMarker);
        _ui = new UiArt(atlas);
        _wandView = new WandView(atlas, content.Spells);
        _feel = new FeelView(_wandView);
        _hud = new WandHud(_ui, content.Spells);
    }

    public SoundCues Cues { get; } = new();

    public MusicMood Mood => new(0, !_advanced);

    public Camera View { get; private set; }

    public Settings Settings { get; set; } = new();

    public Position WizardPosition => _run.World.Get<Position>(_wizard);

    public MaterialLayer Layer => _layer;

    /// <summary>The Entities: the Wizard, the Training Dummies and the Projectiles.</summary>
    public World World => _run.World;

    /// <summary>The Wizard's Wand.</summary>
    public Wand Wand => _wand.Wand;

    public (int X, int Y) AimOrigin { get; private set; } = (Framebuffer.WorldWidth / 2, Framebuffer.WorldHeight / 2);

    /// <summary>Lights queued for the last frame drawn.</summary>
    public int Lights => _renderer.Lights.LastCount;

    public void Step(long tick, in TickInput input)
    {
        _motion.Capture(_run.World);
        var before = WizardPosition;
        _run.Step(_ticks++, input);
        _layer.Step();
        _advanced = true;
        _wandView.Record(_projectiles.Impacts, _ticks);
        _feel.Step(_ticks, input, true);
        if (_run.World.Get<Wizard>(_wizard).Roll == WizardSystem.RollTicks - 1)
        {
            _feel.Rolled(WizardPosition.CellX, WizardPosition.CellY);
            Cues.Raise(SoundCue.Roll);
        }

        if (_wand.LastCast is { Projectiles: [var first, ..] })
        {
            _feel.Cast(input.Aim, _wandView.Glow(first.Spell, first.Stats.Trail));
        }

        _feel.Hit(_projectiles.Impacts);
        RaiseCues(before);
    }

    /// <summary>Draws the latest tick with the Reticle <see cref="WandView.ReticleReach"/> along the Aim, where a pad puts it.</summary>
    public void Render(Framebuffer target)
    {
        DrawWorld(target, Motion.Full);
        var (x, y) = IntMath.Around(AimOrigin.X, AimOrigin.Y, WandView.ReticleReach, _run.Input.Aim);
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
        _run.HashState(hasher);
        _layer.HashState(hasher);
        Wand.AddTo(hasher);
    }

    public void DumpState(TextWriter writer)
    {
        var p = WizardPosition;
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"room: ticks={_ticks}"));
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"wizard: x={p.X} y={p.Y}"));
        var wand = Wand;
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"wand: mana={wand.Mana}/{wand.MaxMana} wait={wand.Wait} recharging={wand.Recharging} deck={string.Join(',', wand.Deck)} discard={string.Join(',', wand.Discard)}"));
        _run.DumpState(writer);
        _layer.DumpState(writer);
    }

    public void Dispose()
    {
        _run.Dispose();
        _layer.Dispose();
    }

    /// <summary>Sets every Cell of oil in <paramref name="box"/> alight.</summary>
    private void Ignite(CellBox box)
    {
        for (var y = box.Top; y <= box.Bottom; y++)
        {
            for (var x = box.Left; x <= box.Right; x++)
            {
                if (_layer.TryGetCell(x, y, out var cell) && cell.Material == MaterialId.Oil)
                {
                    _layer.Place(x, y, MaterialId.Fire);
                }
            }
        }
    }

    private void RaiseCues(Position before)
    {
        var wizard = WizardPosition;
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
            Cues.Raise(impact.Kind == ImpactKind.Quench ? SoundCue.Steam : SoundCue.Impact, impact.X - wizard.CellX, impact.Y - wizard.CellY);
        }

        if (wizard != before && _ticks % FootstepTicks == 0 && _layer.TryGetCell(wizard.CellX, wizard.CellY, out var underfoot))
        {
            Cues.Raise(SoundCues.Footstep(underfoot.Material));
        }
    }

    /// <summary>
    /// Draws the world <paramref name="blend"/>/<see cref="Motion.Full"/> of the way from the tick before
    /// the latest to it, with whatever <paramref name="lights"/> queues added to the frame's own lights.
    /// </summary>
    internal void DrawWorld(Framebuffer target, int blend, Action<LightList>? lights = null)
    {
        var world = _run.World;
        var now = WizardPosition;
        var wizard = _motion.At(_wizard, now, blend);
        var bounds = TestRoomScript.Bounds;
        var camera = Camera.CenteredOn(wizard, target.Width, target.Height);
        var (left, top) = (Keep(camera.Left, bounds.Left, bounds.Right, target.Width), Keep(camera.Top, bounds.Top, bounds.Bottom, target.Height));
        var leaned = _feel.Lean(new Camera(left, top, left == camera.Left ? camera.SubX : 0, top == camera.Top ? camera.SubY : 0), blend);
        camera = _feel.Shaken(leaned, blend, Settings.ShakePercent);

        _renderer.Begin(target, camera, _layer);
        _renderer.Lights.Field.Roofed = true;
        _props.Queue(_renderer, camera, target.Width, target.Height, TestRoomScript.Fixtures, lit: true, _ticks);

        var input = _run.Input;
        var walking = input.MoveX != 0 || input.MoveY != 0;
        var facing = input.Has(InputActions.Cast) ? Facing(input.Aim)
            : !walking ? WizardFacing.Down
            : Math.Abs((int)input.MoveY) > Math.Abs((int)input.MoveX) ? (input.MoveY > 0 ? WizardFacing.Down : WizardFacing.Up)
            : WizardFacing.Side;
        var frames = SpriteNames.WizardIdleFrames + SpriteNames.WizardWalkFrames;
        var frame = walking
            ? SpriteNames.WizardIdleFrames + (int)(_ticks / WalkTicks % SpriteNames.WizardWalkFrames)
            : (int)(_ticks / IdleTicks % SpriteNames.WizardIdleFrames);
        var body = world.Get<Wizard>(_wizard);
        var facingLeft = body.FacingLeft;
        var flip = facing == WizardFacing.Side && facingLeft;
        var lift = 0;
        if (body.Rolling)
        {
            (facing, flip, lift) = FeelView.Tumble(body);
            flip &= facing == WizardFacing.Side;
            frame = SpriteNames.WizardIdleFrames;
        }

        var (rx, ry) = _feel.Recoil();
        _renderer.Sprites.AddWizard(_wizardSprites[((int)facing * frames) + frame], wizard.CellX + rx, wizard.CellY + ry - lift, flip, _marker, wizard.CellY - 2);
        var focus = WandSystem.Focus(wizard, facingLeft);
        AimOrigin = (leaned.ScreenX(focus.CellX), leaned.ScreenY(focus.CellY - Projectile.Height));
        _feel.Queue(_renderer.Lights, focus.CellX + rx, focus.CellY + ry, Settings.Flashes);
        _wandView.Queue(_renderer, world, _motion, blend, _ticks, Settings.Flashes);

        // The lantern is cast from the Wizard's feet, so what stands round it throws shadows, seen from where the latest tick stood it.
        _renderer.Lights.AddShadowed(wizard.CellX, wizard.CellY - 1, 30, LanternLight, from: (now.CellX, now.CellY - 1));
        _renderer.Lights.AddShadowed(wizard.CellX, wizard.CellY - 1, 60, LanternLight, 150, (now.CellX, now.CellY - 1));

        lights?.Invoke(_renderer.Lights);
        _renderer.Weather = Motes;
        _renderer.AmbientLight = Dungeon;
        _renderer.Lights.Detail = Settings.Lighting;
        _renderer.Render(target, camera, _layer, weatherTime: (_ticks * Motion.Full) + blend);
        View = _advanced ? camera : camera with { SubX = 0, SubY = 0 };
        _feel.DrawOver(target, View with { SubX = 0, SubY = 0 }, world, _motion, blend, camera.ScreenX(focus.CellX + rx), camera.ScreenY(focus.CellY - Projectile.Height + ry), Settings.Flashes);
    }

    /// <summary>The Wizard's Sprite while it casts: up or down within an eighth of a turn of straight up or down, else to the side.</summary>
    internal static WizardFacing Facing(int aim)
    {
        var a = ((aim % Turns.Whole) + Turns.Whole) % Turns.Whole;
        return a <= Turns.Whole / 8 || a >= Turns.Whole * 7 / 8 ? WizardFacing.Up
            : a >= Turns.Whole * 3 / 8 && a <= Turns.Whole * 5 / 8 ? WizardFacing.Down
            : WizardFacing.Side;
    }

    /// <summary>The damage shown over the Training Dummies, the Reticle at the pointer and the Wand's corner, over the drawn world.</summary>
    private void DrawOverlay(Framebuffer target, int pointerX, int pointerY)
    {
        WandView.DrawDamage(target, View with { SubX = 0, SubY = 0 }, _run.World);
        _wandView.DrawReticle(target, _ui, pointerX, pointerY);
        _feel.DrawReticle(target, pointerX, pointerY, Wand);
        _hud.Draw(target, Wand);
    }

    /// <summary>The view's start on one axis kept within the Room, or centering the Room when the view is wider than it.</summary>
    private static int Keep(int start, int low, int high, int view) =>
        high - low + 1 <= view ? ((low + high + 1) / 2) - (view / 2) : Math.Clamp(start, low, high + 1 - view);

    /// <summary>Marks each pixel's alpha: 255 where it stays still on screen (the Sprites marked still, such as the Wizard), 0 where it shifts with the world.</summary>
    private void MarkStill(Framebuffer target)
    {
        var pixels = MemoryMarshal.Cast<Rgba32, uint>(target.Pixels);
        var marks = _renderer.Drawn;
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = (pixels[i] & 0x00ffffffu) | ((marks[i] & SpriteBatch.Still) != 0 ? 0xff000000u : 0u);
        }
    }
}
