using System.Globalization;
using System.Runtime.InteropServices;
using Arch.Core;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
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

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The game as it plays: the Wizard crossing a Floor of generated Rooms joined by Passages, from the
/// start Room to the stairs down in the exit Room, then a Floor Cleared screen and on to the next Floor,
/// without end. Doors open as the Wizard comes up to them; a guarded Room locks its Doors until it is
/// cleared. The camera settles inside the Room the Wizard is in and follows it along the Passages; a
/// minimap in the corner shows the Rooms discovered so far.
/// </summary>
public sealed class FloorScene : IPlayScene, IDisposable
{
    public const string Name = "floor";

    /// <summary>Ticks the Floor Cleared screen shows before the next Floor; the world holds still meanwhile.</summary>
    public const int ClearedTicks = 150;

    /// <summary>Cells the Wizard goes into a Room while the camera settles inside it.</summary>
    public const int Settle = 48;

    private const int WalkTicks = 7;
    private const int IdleTicks = 36;
    private const int FootstepTicks = 14;

    // Chunks of the next Floor built per tick of the Floor Cleared screen: its Rooms and Passages are ready by the time it ends.
    private const int PreparePerTick = 4;

    private static readonly AmbientLight Dungeon = AmbientLight.Even(new(96, 98, 132), new(196, 192, 220));
    private static readonly Rgba32 LanternLight = LightColors.Dimmed(LightColors.Lantern, 150);
    private static readonly Rgba32 StairsLight = LightColors.Dimmed(LightColors.Crystal, 170);
    private static readonly Rgba32 LockLight = new(220, 60, 60);
    private static readonly Weather Motes = Weather.Drizzle with { StreaksPerSquare = 0 };

    private readonly Run _run;
    private readonly FloorChunks _chunks;
    private readonly MaterialLayer _layer;
    private readonly Entity _wizard;
    private readonly WorldRenderer _renderer;
    private readonly StructureView _props;
    private readonly FloorView _view;
    private readonly Motion _motion = new();
    private readonly int[] _wizardSprites;
    private readonly int _marker;
    private readonly List<Prop> _floorProps = [];
    private long _ticks;
    private int _cleared;

    // Presentation only: whether the last tick moved the world.
    private bool _advanced;

    /// <param name="workers">Threads updating chunks; any count gives the same result (ADR 0002).</param>
    public FloorScene(ulong seed, Content content, SpriteAtlas? atlas = null, int workers = MaterialLayerOptions.PlayWorkers)
    {
        atlas ??= PlaceholderAtlas.Create();
        _chunks = new FloorChunks(seed, content);
        _chunks.Prepare(1, int.MaxValue);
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
        _wizard = _run.World.Create(default(Position), default(Wizard));
        _run.Add(new WizardSystem(_wizard, _layer));
        Enter(1);

        _renderer = new WorldRenderer(atlas);
        _props = new StructureView(atlas);
        _view = new FloorView();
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

    /// <summary>The Floor being played.</summary>
    public Floor Floor { get; private set; } = null!;

    public Position WizardPosition => _run.World.Get<Position>(_wizard);

    public MaterialLayer Layer => _layer;

    /// <summary>Ticks left on the Floor Cleared screen; 0 while playing.</summary>
    public int Cleared => _cleared;

    /// <summary>Lights queued for the last frame drawn.</summary>
    public int Lights => _renderer.Lights.LastCount;

    public void Step(long tick, in TickInput input)
    {
        _motion.Capture(_run.World);
        if (_cleared > 0)
        {
            _advanced = false;
            _chunks.Prepare(Floor.Depth + 1, PreparePerTick);
            if (--_cleared == 0)
            {
                Enter(Floor.Depth + 1);
            }

            _ticks++;
            return;
        }

        var before = WizardPosition;
        _run.Step(_ticks++, input);
        var at = WizardPosition;
        _layer.SetFocus(at.CellX, at.CellY);
        _layer.Step();
        Floor.Update(_layer, at.CellX, at.CellY);
        _advanced = true;
        RaiseCues(before);
        if (Floor.Reached)
        {
            _cleared = ClearedTicks;
        }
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
        hasher.Add(_cleared);
        Floor.AddTo(hasher);
        _run.HashState(hasher);
        _layer.HashState(hasher);
    }

    public void DumpState(TextWriter writer)
    {
        var p = WizardPosition;
        var plan = Floor.Plan;
        var inv = CultureInfo.InvariantCulture;
        writer.WriteLine(string.Create(inv, $"floor: depth={Floor.Depth} seed={plan.Seed} rooms={plan.Rooms.Count} doors={plan.Doors.Count} start={plan.Start} exit={plan.Exit} current={Floor.Current} cleared={_cleared} ticks={_ticks}"));
        foreach (var room in plan.Rooms)
        {
            var doors = string.Join(' ', room.Doors.Select(d => string.Create(inv, $"{d}:{Floor.DoorAt(d).ToString().ToLowerInvariant()}->{plan.Beyond(d)}")));
            writer.WriteLine(string.Create(inv, $"room {room.Index}: {_run.Content.RoomKinds[room.Kind].Id.Key} inside=({room.Inside.Left}, {room.Inside.Top})-({room.Inside.Right}, {room.Inside.Bottom}) discovered={Floor.IsDiscovered(room.Index)} doors {doors}"));
        }

        writer.WriteLine(string.Create(inv, $"wizard: x={p.X} y={p.Y}"));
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
        _chunks.Release(depth - 1);
        _floorProps.Clear();
        _floorProps.AddRange(_chunks.Structures(depth).SelectMany(s => s.Props));
        var (x, y) = Floor.Plan.ShapeOf(Floor.Plan.Start).Center;
        _layer.SetFocus(x, y);
        (x, y) = Body.NearestFit(_layer, x, y, WizardSystem.Radius);
        _run.World.Get<Position>(_wizard) = Position.FromCells(x, y);
        Floor.Update(_layer, x, y);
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

    /// <summary>Draws the world <paramref name="blend"/>/<see cref="Motion.Full"/> of the way from the tick before the latest to it, with the minimap and the Floor Cleared screen over it.</summary>
    private void DrawWorld(Framebuffer target, int blend)
    {
        var now = WizardPosition;
        var wizard = _motion.At(_wizard, now, blend);
        var camera = CameraOn(wizard, target.Width, target.Height);

        _renderer.Begin(target, camera, _layer);
        _renderer.Lights.Field.Roofed = true;
        _props.Queue(_renderer, camera, target.Width, target.Height, _floorProps, lit: true, _ticks);
        QueueFloorLights(_renderer.Lights);

        var input = _run.Input;
        var walking = _cleared == 0 && (input.MoveX != 0 || input.MoveY != 0);
        var facing = !walking ? WizardFacing.Down
            : Math.Abs((int)input.MoveY) > Math.Abs((int)input.MoveX) ? (input.MoveY > 0 ? WizardFacing.Down : WizardFacing.Up)
            : WizardFacing.Side;
        var frames = SpriteNames.WizardIdleFrames + SpriteNames.WizardWalkFrames;
        var frame = walking
            ? SpriteNames.WizardIdleFrames + (int)(_ticks / WalkTicks % SpriteNames.WizardWalkFrames)
            : (int)(_ticks / IdleTicks % SpriteNames.WizardIdleFrames);
        var flip = facing == WizardFacing.Side && _run.World.Get<Wizard>(_wizard).FacingLeft;
        _renderer.Sprites.AddWizard(_wizardSprites[((int)facing * frames) + frame], wizard.CellX, wizard.CellY, flip, _marker, wizard.CellY - 2);
        _renderer.Lights.AddShadowed(wizard.CellX, wizard.CellY - 1, 30, LanternLight, from: (now.CellX, now.CellY - 1));
        _renderer.Lights.AddShadowed(wizard.CellX, wizard.CellY - 1, 60, LanternLight, 150, (now.CellX, now.CellY - 1));

        _renderer.Weather = Motes;
        _renderer.AmbientLight = Dungeon;
        _renderer.Lights.Detail = Settings.Lighting;
        _renderer.Render(target, camera, _layer, weatherTime: (_ticks * Motion.Full) + blend);
        View = _advanced ? camera : camera with { SubX = 0, SubY = 0 };

        _view.DrawMinimap(target, Floor, wizard.CellX, wizard.CellY);
        if (_cleared > 0)
        {
            _view.DrawCleared(target, Floor.Depth);
        }
    }

    /// <summary>The glow over the exit stairs and a red glow at every locked Door, lights that stand still, so the Light Field bakes them.</summary>
    private void QueueFloorLights(LightList lights)
    {
        var plan = Floor.Plan;
        var (sx, sy) = plan.ShapeOf(plan.Exit).Stairs.Center;
        lights.Field.AddPoint(sx, sy, 56, StairsLight, 220);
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
    /// The camera for the Wizard drawn at <paramref name="wizard"/>: centered on it in a Passage, and
    /// inside the Room it stands in (centered on the Room when the Room fits the view), easing from the one
    /// to the other over the first <see cref="Settle"/> Cells into the Room, so it never jumps.
    /// </summary>
    private Camera CameraOn(Position wizard, int width, int height)
    {
        var (x, y) = ((long)wizard.X - (width / 2 * Position.SubCells), (long)wizard.Y - (height / 2 * Position.SubCells));
        var room = Floor.Plan.RoomAt(wizard.CellX, wizard.CellY);
        if (room >= 0)
        {
            var plan = Floor.Plan.Rooms[room];
            var (inside, bounds) = (plan.Inside, plan.Bounds);
            var depth = Math.Min(Math.Min(wizard.CellX - inside.Left, inside.Right - wizard.CellX), Math.Min(wizard.CellY - inside.Top, inside.Bottom - wizard.CellY));
            var settle = Math.Clamp(depth * Motion.Full / Settle, 0, Motion.Full);
            x += (Keep(x, bounds.Left, bounds.Right, width) - x) * settle / Motion.Full;
            y += (Keep(y, bounds.Top, bounds.Bottom, height) - y) * settle / Motion.Full;
        }

        return new Camera((int)(x >> Position.SubCellShift), (int)(y >> Position.SubCellShift), (int)(x & (Position.SubCells - 1)), (int)(y & (Position.SubCells - 1)));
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
        for (var y = 0; y < target.Height; y++)
        {
            for (int x = 0, i = y * target.Width; x < target.Width; x++, i++)
            {
                var still = (marks[i] & SpriteBatch.Still) != 0 || _cleared > 0 || hud.Contains(x, y);
                pixels[i] = (pixels[i] & 0x00ffffffu) | (still ? 0xff000000u : 0u);
            }
        }
    }
}
