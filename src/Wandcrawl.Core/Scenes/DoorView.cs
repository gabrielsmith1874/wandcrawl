using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// How the Floor's Doors look: an iron gate over every shut Door's slab, across its doorway or along it,
/// and on a locked one the red sigil that seals it, lit by the Door's glow baked into the Light Field. An
/// open Door shows only its doorway. When a Door's slab comes or goes, its gate's two leaves slide apart
/// into the walls or together over <see cref="SlideTicks"/> ticks, puffing dust where they go in and where
/// they meet; the slab itself moves at once. Presentation only.
/// </summary>
internal sealed class DoorView(SpriteAtlas atlas, Effects effects)
{
    /// <summary>Ticks each frame of a sliding gate holds.</summary>
    public const int TicksPerFrame = 2;

    /// <summary>Ticks after its slab moved that a gate comes to rest, open or shut.</summary>
    public const int SlideTicks = (SpriteNames.GateFrames - 1) * TicksPerFrame;

    // Doors this far outside the view are skipped.
    private const int Reach = 64;
    private const int GateDeep = 12;
    private const int Sub = Position.SubCells;

    // When a gate that has not moved on this Floor last moved: long enough ago to be at rest.
    private const long AtRest = long.MinValue / 2;

    private readonly int[] _across = [.. Enumerable.Range(0, SpriteNames.GateFrames).Select(f => atlas.IndexOf(SpriteNames.DoorAcross(f)))];
    private readonly int[] _along = [.. Enumerable.Range(0, SpriteNames.GateFrames).Select(f => atlas.IndexOf(SpriteNames.DoorAlong(f)))];
    private readonly int _seal = atlas.IndexOf(SpriteNames.DoorSeal);

    // The Floor the gates belong to, and the tick each Door's slab last moved.
    private Floor? _floor;
    private long[] _moved = [];

    /// <summary>Whether a Door going from <paramref name="before"/> to <paramref name="now"/> moves its slab: between closed and locked it stays.</summary>
    public static bool Moves(DoorState before, DoorState now) => now != before && (now == DoorState.Open || before == DoorState.Open);

    /// <summary>
    /// Which frame of its gate a Door shows <paramref name="age"/> ticks after its slab last moved, <paramref name="open"/>
    /// or not: 0 when shut, one past the last frame when gone. A gate is already moving on the tick its slab moves.
    /// </summary>
    public static int Frame(bool open, long age)
    {
        var step = (int)(Math.Clamp(age, 0, SlideTicks) / TicksPerFrame);
        return open ? Math.Min(SpriteNames.GateFrames, 1 + step) : Math.Max(0, SpriteNames.GateFrames - 1 - step);
    }

    /// <summary>
    /// Follows the Doors of <paramref name="floor"/> for the tick that has just made it <paramref name="tick"/>, each
    /// <paramref name="before"/> it as it was: a gate starts to slide where its slab moved, and dust puffs as it goes.
    /// </summary>
    public void Step(Floor floor, ReadOnlySpan<DoorState> before, long tick)
    {
        var doors = floor.Plan.Doors;
        if (floor != _floor)
        {
            _floor = floor;
            _moved = new long[doors.Count];
            Array.Fill(_moved, AtRest);
        }

        for (var i = 0; i < doors.Count; i++)
        {
            var now = floor.DoorAt(i);
            var door = doors[i];
            var (cx, cy) = door.Center;
            if (Moves(before[i], now))
            {
                _moved[i] = tick;
                if (now == DoorState.Open)
                {
                    // Where the leaves go into the walls.
                    var (x0, y0, x1, y1) = door.Side is Side.North or Side.South ? (door.Opening.Left, cy, door.Opening.Right, cy) : (cx, door.Opening.Top, cx, door.Opening.Bottom);
                    Puff(x0, y0, 5);
                    Puff(x1, y1, 5);
                }
            }
            else if (now != DoorState.Open && tick - _moved[i] == SlideTicks)
            {
                // The leaves meet.
                Puff(cx, cy, 8);
                effects.Spray(MoteKind.Debris, EffectLook.Dust, cx * Sub, cy * Sub, Sub * 6, 3, 90, 0, Turns.Whole, 26, lift: 40);
            }
        }
    }

    /// <summary>Queues the gates and seals of <paramref name="floor"/>'s shut and sliding Doors near the view of <paramref name="camera"/> at <paramref name="tick"/>.</summary>
    public void Queue(WorldRenderer renderer, Floor floor, Camera camera, int width, int height, long tick)
    {
        var plan = floor.Plan;
        for (var i = 0; i < plan.Doors.Count; i++)
        {
            var frame = FrameOf(floor, i, tick);
            var door = plan.Doors[i];
            var (cx, cy) = door.Center;
            if (frame == SpriteNames.GateFrames || cx < camera.Left - Reach || cx > camera.Left + width + Reach || cy < camera.Top - Reach || cy > camera.Top + height + Reach)
            {
                continue;
            }

            var across = door.Side is Side.North or Side.South;
            var (x, y) = across ? (door.Opening.Left, cy - (GateDeep / 2)) : (cx - (GateDeep / 2), door.Opening.Top);
            renderer.Sprites.Add(across ? _across[frame] : _along[frame], x, y, SpriteLayer.Scenery);
            if (floor.DoorAt(i) == DoorState.Locked && frame == 0)
            {
                renderer.Sprites.Add(_seal, cx, cy, SpriteLayer.Scenery);
            }
        }
    }

    /// <summary>Which frame of its gate Door <paramref name="door"/> of <paramref name="floor"/> shows at <paramref name="tick"/>, as <see cref="Frame"/> says; at rest on a Floor not yet stepped.</summary>
    public int FrameOf(Floor floor, int door, long tick) =>
        Frame(floor.DoorAt(door) == DoorState.Open, floor == _floor ? tick - _moved[door] : SlideTicks);

    private void Puff(int x, int y, int count) =>
        effects.Spray(MoteKind.Smoke, EffectLook.Dust, x * Sub, y * Sub, Sub * 3, count, 60, 0, Turns.Whole, 36, lift: 30, size: 3);
}
