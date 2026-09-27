using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Ui;

/// <summary>
/// The Travel Map's state, stepped by Tick Inputs: the Rooms found drawn large, where the Wizard picks a
/// Room found and no longer guarded and is taken there at once. It opens only where the Wizard has
/// Haste, so never in a fight. The move keys step the highlight to the nearest Room that way and Confirm
/// travels to it; the pointer highlights the Room under it and a click travels. A Map or Edit press
/// closes it. Simulation state, hashed; its scene holds the world still while it is open (a Standstill).
/// </summary>
public sealed class TravelMap : IStateHashed
{
    /// <summary>Cells to one pixel of the Travel Map.</summary>
    public const int Scale = 8;

    private const int StickThreshold = TickInput.MoveMax / 2;

    private (int X, int Y) _lastMove;
    private (int X, int Y) _pointer;

    public bool IsOpen { get; private set; }

    /// <summary>The Room highlighted, or -1.</summary>
    public int Highlight { get; private set; } = -1;

    /// <summary>Ticks left showing why the map did not open; while above 0, it just refused.</summary>
    public int RefusedTicks { get; private set; }

    /// <summary>The Room the Wizard travels to on this tick, or -1.</summary>
    public int Chosen { get; private set; } = -1;

    /// <summary>The Sound Cue of this tick's change, if any.</summary>
    public SoundCue? Sound { get; private set; }

    /// <summary>Cells a Passage toward a Room not yet found shows past the Room it leads from.</summary>
    public const int Stub = 64;

    /// <summary>The Cells the maps show: every Room found, walls included, and room for the Passages leading from them.</summary>
    public static Box Shown(Floor floor)
    {
        var (left, top, right, bottom) = (int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
        var rooms = floor.Plan.Rooms;
        for (var i = 0; i < rooms.Count; i++)
        {
            if (floor.IsDiscovered(i))
            {
                var b = rooms[i].Bounds;
                (left, top, right, bottom) = (Math.Min(left, b.Left), Math.Min(top, b.Top), Math.Max(right, b.Right), Math.Max(bottom, b.Bottom));
            }
        }

        return left > right ? floor.Plan.Area : new Box(left - Stub, top - Stub, right + Stub, bottom + Stub);
    }

    /// <summary>Where the Floor's Cell (0, 0) falls on screen: the Rooms found centered in the view.</summary>
    public static (int X, int Y) Origin(Floor floor)
    {
        var shown = Shown(floor);
        return (((Framebuffer.WorldWidth - (shown.Width / Scale)) / 2) - (shown.Left / Scale),
            ((Framebuffer.WorldHeight - (shown.Height / Scale)) / 2) - (shown.Top / Scale));
    }

    /// <summary>A box of Cells on screen.</summary>
    public static Box OnScreen(Floor floor, Box cells) => OnScreen(Origin(floor), cells);

    /// <summary>A box of Cells on screen, from an <see cref="Origin(Floor)"/> worked out once.</summary>
    public static Box OnScreen((int X, int Y) origin, Box cells) =>
        new(origin.X + (cells.Left / Scale), origin.Y + (cells.Top / Scale), origin.X + (cells.Right / Scale), origin.Y + (cells.Bottom / Scale));

    /// <summary>Whether the Wizard can travel to <paramref name="room"/>: found, not guarded, and not where it stands.</summary>
    public static bool CanReach(Floor floor, int room) =>
        room >= 0 && room != floor.Current && floor.IsDiscovered(room) && !floor.IsGuarded(room);

    /// <summary>The Room the Wizard can travel to under screen pixel (<paramref name="x"/>, <paramref name="y"/>), or -1.</summary>
    public static int RoomUnder(Floor floor, int x, int y)
    {
        var origin = Origin(floor);
        var rooms = floor.Plan.Rooms;
        for (var i = 0; i < rooms.Count; i++)
        {
            if (CanReach(floor, i) && OnScreen(origin, rooms[i].Inside).Contains(x, y))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// One tick. Closed, a Map press opens the map unless <paramref name="allowed"/> is false; open, it
    /// takes the move keys, Confirm and the pointer, and a Map or Edit press closes it.
    /// </summary>
    public void Step(in TickInput input, Floor floor, bool allowed)
    {
        (Chosen, Sound) = (-1, null);
        RefusedTicks = Math.Max(0, RefusedTicks - 1);
        var move = (Axis(input.MoveX), Axis(input.MoveY));
        var stepped = move != _lastMove ? move : (0, 0);
        _lastMove = move;
        var pointer = ((int)input.PointerX, (int)input.PointerY);
        if (!IsOpen)
        {
            if (input.Has(InputActions.Map) && !allowed)
            {
                (RefusedTicks, Sound) = (WandEditor.RefusalTicks, SoundCue.Refused);
            }
            else if (input.Has(InputActions.Map))
            {
                (IsOpen, Highlight, RefusedTicks, Sound, _pointer) = (true, -1, 0, SoundCue.MenuOpen, pointer);
            }

            return;
        }

        if (input.Has(InputActions.Map) || input.Has(InputActions.Edit))
        {
            (IsOpen, Highlight, Sound) = (false, -1, SoundCue.Click);
            return;
        }

        if (stepped != (0, 0) && Toward(floor, stepped) is var next and >= 0)
        {
            (Highlight, Sound) = (next, SoundCue.MenuMove);
        }

        var under = RoomUnder(floor, pointer.Item1, pointer.Item2);
        if (pointer != _pointer && under >= 0)
        {
            Highlight = under;
        }

        _pointer = pointer;

        // The pad's A presses the pointer and confirms at once; off the highlight its resting cursor must not win.
        var travel = input.Has(InputActions.PointerPressed) && under >= 0 && (under == Highlight || !input.Has(InputActions.Confirm)) ? under
            : input.Has(InputActions.Confirm) && CanReach(floor, Highlight) ? Highlight
            : -1;
        if (travel >= 0)
        {
            (IsOpen, Highlight, Chosen, Sound) = (false, -1, travel, SoundCue.Click);
        }
    }

    public void AddTo(StateHasher hasher)
    {
        hasher.Add(IsOpen ? 1 : 0);
        hasher.Add(Highlight);
        hasher.Add(RefusedTicks);
        hasher.Add(_lastMove.X);
        hasher.Add(_lastMove.Y);
        hasher.Add(_pointer.X);
        hasher.Add(_pointer.Y);
    }

    private static int Axis(int value) => value >= StickThreshold ? 1 : value <= -StickThreshold ? -1 : 0;

    /// <summary>The Room the Wizard can travel to nearest the highlight (or the Wizard's Room) along (<paramref name="dx"/>, <paramref name="dy"/>), or -1.</summary>
    private int Toward(Floor floor, (int X, int Y) direction)
    {
        var from = Highlight >= 0 ? Highlight : floor.Current;
        if (from < 0)
        {
            return FirstReachable(floor);
        }

        var (fx, fy) = floor.Plan.Rooms[from].Inside.Center;
        var (best, bestCost) = (-1, long.MaxValue);
        foreach (var room in floor.Plan.Rooms)
        {
            if (!CanReach(floor, room.Index))
            {
                continue;
            }

            var (x, y) = room.Inside.Center;
            var (along, across) = direction.X != 0 ? ((x - fx) * direction.X, y - fy) : ((y - fy) * direction.Y, x - fx);

            // Rooms off to the side count for more than rooms straight ahead.
            var cost = along <= 0 ? long.MaxValue : along + (2L * Math.Abs(across));
            if (cost < bestCost)
            {
                (best, bestCost) = (room.Index, cost);
            }
        }

        return best;
    }

    private static int FirstReachable(Floor floor)
    {
        foreach (var room in floor.Plan.Rooms)
        {
            if (CanReach(floor, room.Index))
            {
                return room.Index;
            }
        }

        return -1;
    }
}
