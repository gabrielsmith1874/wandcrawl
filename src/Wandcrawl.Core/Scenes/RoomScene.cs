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

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The Wizard walking the hand-built test Room (<see cref="TestRoomScript"/>), lit by its braziers,
/// the oil set alight at its start and the Wizard's lantern, with the Materials acting all the while. The scene the
/// shell plays until Rooms are generated; it proves the pipeline from input to lit frame end to end.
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

    private readonly Run _run;
    private readonly MaterialLayer _layer;
    private readonly Entity _wizard;
    private readonly WorldRenderer _renderer;
    private readonly StructureView _props;
    private readonly Motion _motion = new();
    private readonly int[] _wizardSprites;
    private readonly int _marker;
    private long _ticks;

    // Presentation only: whether the last tick moved the world.
    private bool _advanced;

    /// <param name="workers">Threads updating chunks; any count gives the same result (ADR 0002).</param>
    public RoomScene(ulong seed, Content content, SpriteAtlas? atlas = null, int workers = MaterialLayerOptions.PlayWorkers)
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

        _renderer = new WorldRenderer(atlas);
        _props = new StructureView(atlas);
        var frames = Enum.GetValues<WizardFacing>().SelectMany(facing =>
            Enumerable.Range(0, SpriteNames.WizardIdleFrames).Select(f => SpriteNames.Wizard(facing, false, f))
                .Concat(Enumerable.Range(0, SpriteNames.WizardWalkFrames).Select(f => SpriteNames.Wizard(facing, true, f))));
        _wizardSprites = [.. frames.Select(atlas.IndexOf)];
        _marker = atlas.IndexOf(SpriteNames.WizardMarker);
    }

    public SoundCues Cues { get; } = new();

    public MusicMood Mood => new(0, !_advanced);

    public Camera View { get; private set; }

    public Settings Settings { get; set; } = new();

    public Position WizardPosition => _run.World.Get<Position>(_wizard);

    public MaterialLayer Layer => _layer;

    /// <summary>Lights queued for the last frame drawn.</summary>
    public int Lights => _renderer.Lights.LastCount;

    public void Step(long tick, in TickInput input)
    {
        _motion.Capture(_run.World);
        var before = WizardPosition;
        _run.Step(_ticks++, input);
        _layer.Step();
        _advanced = true;
        RaiseCues(before);
    }

    public void Render(Framebuffer target) => DrawWorld(target, Motion.Full);

    public void Render(Framebuffer target, int pointerX, int pointerY) => DrawWorld(target, Motion.Full);

    public void Present(Framebuffer target, int pointerX, int pointerY, int blend)
    {
        DrawWorld(target, _advanced ? blend : Motion.Full);
        MarkStill(target);
    }

    public void HashState(StateHasher hasher)
    {
        hasher.Add(_ticks);
        _run.HashState(hasher);
        _layer.HashState(hasher);
    }

    public void DumpState(TextWriter writer)
    {
        var p = WizardPosition;
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"room: ticks={_ticks}"));
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"wizard: x={p.X} y={p.Y}"));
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
        camera = new Camera(left, top, left == camera.Left ? camera.SubX : 0, top == camera.Top ? camera.SubY : 0);

        _renderer.Begin(target, camera, _layer);
        _renderer.Lights.Field.Roofed = true;
        _props.Queue(_renderer, camera, target.Width, target.Height, TestRoomScript.Fixtures, lit: true, _ticks);

        var input = _run.Input;
        var walking = input.MoveX != 0 || input.MoveY != 0;
        var facing = !walking ? WizardFacing.Down
            : Math.Abs((int)input.MoveY) > Math.Abs((int)input.MoveX) ? (input.MoveY > 0 ? WizardFacing.Down : WizardFacing.Up)
            : WizardFacing.Side;
        var frames = SpriteNames.WizardIdleFrames + SpriteNames.WizardWalkFrames;
        var frame = walking
            ? SpriteNames.WizardIdleFrames + (int)(_ticks / WalkTicks % SpriteNames.WizardWalkFrames)
            : (int)(_ticks / IdleTicks % SpriteNames.WizardIdleFrames);
        var flip = facing == WizardFacing.Side && world.Get<Wizard>(_wizard).FacingLeft;
        _renderer.Sprites.AddWizard(_wizardSprites[((int)facing * frames) + frame], wizard.CellX, wizard.CellY, flip, _marker, wizard.CellY - 2);

        // The lantern is cast from the Wizard's feet, so what stands round it throws shadows, seen from where the latest tick stood it.
        _renderer.Lights.AddShadowed(wizard.CellX, wizard.CellY - 1, 30, LanternLight, from: (now.CellX, now.CellY - 1));
        _renderer.Lights.AddShadowed(wizard.CellX, wizard.CellY - 1, 60, LanternLight, 150, (now.CellX, now.CellY - 1));

        lights?.Invoke(_renderer.Lights);
        _renderer.Weather = Motes;
        _renderer.AmbientLight = Dungeon;
        _renderer.Lights.Detail = Settings.Lighting;
        _renderer.Render(target, camera, _layer, weatherTime: (_ticks * Motion.Full) + blend);
        View = _advanced ? camera : camera with { SubX = 0, SubY = 0 };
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
