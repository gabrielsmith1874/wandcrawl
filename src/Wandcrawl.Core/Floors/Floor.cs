using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Floors;

/// <summary>Whether a Door lets walkers through.</summary>
public enum DoorState : byte
{
    Open,

    /// <summary>Shut by a slab until the Wizard comes up to it.</summary>
    Closed,

    /// <summary>Shut by a slab until the Room it belongs to is cleared.</summary>
    Locked,
}

/// <summary>
/// One Floor in play: its <see cref="Plan"/>, the state of every Door, which Rooms the Wizard has
/// discovered and which are guarded, and whether the Wizard has reached the exit. Each tick
/// <see cref="Update"/> follows the Wizard: a Closed Door opens as it comes up to it, a guarded Room
/// locks its Doors once it is inside, and every Door's slab is kept in the Material Layer as its state
/// says, even in chunks regenerated since. Simulation state, covered by the State Hash.
/// </summary>
public sealed class Floor : IStateHashed
{
    /// <summary>Cells from a Closed Door within which the Wizard opens it.</summary>
    public const int OpenReach = 20;

    /// <summary>Cells the Wizard must be inside a guarded Room, past its Doors, before they lock.</summary>
    public const int LockDepth = 12;

    /// <summary>What fills a shut Door's gap: a slab of stone as high as the walls.</summary>
    public static readonly Cell Slab = Cell.Bare(MaterialId.Stone, (byte)(FloorPlan.FloorHeight + StructureScript.WallRise));

    private readonly DoorState[] _doors;
    private readonly bool[] _discovered;
    private readonly bool[] _guarded;

    /// <param name="depth">Which Floor of the run this is, from 1.</param>
    public Floor(FloorPlan plan, int depth)
    {
        Plan = plan;
        Depth = depth;
        _doors = [.. Enumerable.Repeat(DoorState.Closed, plan.Doors.Count)];
        _discovered = new bool[plan.Rooms.Count];
        _guarded = new bool[plan.Rooms.Count];
    }

    public FloorPlan Plan { get; }

    public int Depth { get; }

    /// <summary>The Room the Wizard stands in, walls and Door gaps included; -1 in a Passage.</summary>
    public int Current { get; private set; } = -1;

    /// <summary>Whether the Wizard has gone down the exit stairs, which work only once the exit Room is not guarded.</summary>
    public bool Reached { get; private set; }

    public DoorState DoorAt(int door) => _doors[door];

    public bool IsDiscovered(int room) => _discovered[room];

    public bool IsGuarded(int room) => _guarded[room];

    /// <summary>Marks Room <paramref name="room"/> as holding enemies: its Doors lock once the Wizard is inside, until <see cref="Clear"/>.</summary>
    public void Guard(int room) => _guarded[room] = true;

    /// <summary>Marks Room <paramref name="room"/> as cleared: it is no longer guarded, and its locked Doors open.</summary>
    public void Clear(int room)
    {
        _guarded[room] = false;
        foreach (var door in Plan.Rooms[room].Doors)
        {
            if (_doors[door] == DoorState.Locked)
            {
                _doors[door] = DoorState.Open;
            }
        }
    }

    /// <summary>Follows the Wizard standing on world Cell (<paramref name="x"/>, <paramref name="y"/>) for one tick.</summary>
    public void Update(MaterialLayer layer, int x, int y)
    {
        Current = Plan.RoomAt(x, y);
        if (Current >= 0)
        {
            var room = Plan.Rooms[Current];
            _discovered[Current] |= room.Inside.Contains(x, y);
            if (_guarded[Current] && room.Inside.Inset(LockDepth).Contains(x, y))
            {
                foreach (var door in room.Doors)
                {
                    _doors[door] = DoorState.Locked;
                }
            }

            // The stairs of a guarded exit, a Boss Room, lead nowhere until its Boss is slain.
            Reached |= Current == Plan.Exit && !_guarded[Current] && Plan.ShapeOf(Current).Landing.Contains(x, y);
        }

        for (var i = 0; i < _doors.Length; i++)
        {
            var opening = Plan.Doors[i].Opening;
            if (_doors[i] == DoorState.Closed && opening.Inset(-OpenReach).Contains(x, y))
            {
                _doors[i] = DoorState.Open;
            }

            if (Mismatched(layer, opening, _doors[i] != DoorState.Open))
            {
                if (_doors[i] == DoorState.Open)
                {
                    layer.Regenerate(opening.Left, opening.Top, opening.Right, opening.Bottom);
                }
                else
                {
                    layer.Fill(opening.Left, opening.Top, opening.Right, opening.Bottom, Slab);
                }
            }
        }
    }

    /// <summary>
    /// Whether a Cell of <paramref name="opening"/> in the Active Chunks disagrees with whether it is
    /// <paramref name="shut"/>. The corners and middle are read, so an opening across a chunk edge is
    /// caught when the chunk holding either part of it is generated afresh.
    /// </summary>
    private static bool Mismatched(MaterialLayer layer, Box opening, bool shut)
    {
        foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[opening.Center, (opening.Left, opening.Top), (opening.Right, opening.Top), (opening.Left, opening.Bottom), (opening.Right, opening.Bottom)])
        {
            if (layer.TryGetCell(x, y, out var cell) && (cell == Slab) != shut)
            {
                return true;
            }
        }

        return false;
    }

    public void AddTo(StateHasher hasher)
    {
        hasher.Add(Plan.Seed);
        hasher.Add(Depth);
        hasher.Add(Current);
        hasher.Add(Reached ? 1 : 0);
        foreach (var door in _doors)
        {
            hasher.Add((int)door);
        }

        for (var i = 0; i < _discovered.Length; i++)
        {
            hasher.Add((_discovered[i] ? 1 : 0) | (_guarded[i] ? 2 : 0));
        }
    }
}
