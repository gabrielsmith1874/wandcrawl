using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Generation;

/// <summary>
/// The example Structure Script: a sunken maze of masonry rooms and corridors in a mossy marsh, laid
/// out by a <see cref="RoomGraph"/>, with a corridor out through each side. Most rooms are drowned in
/// a pool of deep water; the rest are flagstone floors with puddles, frozen in the colder ones, and a
/// pair of statues by the far wall. Decay breaks walls into rubble, grows moss over floors and leaves
/// puddles across the marsh. Braziers flank every way in. Corridors and doorways are
/// <see cref="Hall"/> Cells wide, at least three times the Wizard's width.
/// </summary>
public sealed class FloodedCryptScript : StructureScript
{
    /// <summary>Width of the edge band where the land slopes to the crypt's floor.</summary>
    public const int Margin = 64;

    public const int PoolDepth = 8;

    /// <summary>Width of every corridor, and so of every doorway into a room.</summary>
    public const int Hall = 56;

    public const int Wall = 8;

    private const int Bay = 300;
    private const int PoolInset = 12;
    private const int DrownedPercent = 55;
    private const int IcyPercent = 45;
    private const int StatueInset = 20;
    private const int StatueFoot = 8;

    private readonly RoomGraph _graph;
    private readonly bool[] _drowned;
    private readonly bool[] _icy;

    public FloodedCryptScript(StructureSite site)
        : base(site)
    {
        var rng = RngFor(site, "crypt");
        var area = new Box(site.Left, site.Top, site.Right, site.Bottom).Inset(Margin);
        _graph = new RoomGraph(rng, area, Bay, Wall, Hall, loopPercent: 20, exits: true);
        var rooms = _graph.Rooms;
        _drowned = [.. rooms.Select(_ => rng.NextInt(100) < DrownedPercent)];
        _drowned[rng.NextInt(rooms.Count)] = true;

        // The first and last rooms stay dry, so every crypt has statues.
        (_drowned[0], _drowned[^1]) = (false, false);
        _icy = [.. rooms.Select((_, i) => !_drowned[i] && rng.NextInt(100) < IcyPercent)];
        for (var i = 0; i < rooms.Count; i++)
        {
            if (!_drowned[i])
            {
                var (left, right) = Statues(rooms[i]);
                Props.Add(new Prop(PropKind.Statue, left.X, left.Y));
                Props.Add(new Prop(PropKind.Statue, right.X, right.Y));
            }
        }

        Entrances.AddRange(_graph.Exits);
        foreach (var (x, y) in Doorways(area))
        {
            Props.Add(new Prop(PropKind.Brazier, x, y));
        }
    }

    /// <summary>Whether room <paramref name="room"/> is drowned in a pool.</summary>
    public bool IsDrowned(int room) => _drowned[room];

    public RoomGraph Graph => _graph;

    public override Cell CellAt(int x, int y, Cell land)
    {
        var depth = Site.DepthInside(x, y);
        var room = -1;
        var part = depth < Margin - (2 * Wall) ? RoomPart.Outside : _graph.Classify(x, y, out room);
        if (part == RoomPart.Inside)
        {
            return InsideAt(x, y, room);
        }

        if (part == RoomPart.Wall)
        {
            return Field(1, x, y, 3) > 196 ? Cell.Bare(MaterialId.Rubble, Raise(2)) : Cell.Bare(MaterialId.Masonry, WallTop);
        }

        // The marsh between the rooms; puddles keep clear of the slope, where they would run off.
        var marsh = Field(2, x, y, 4) > 150 ? MaterialId.Moss : MaterialId.Grass;
        if (depth < Margin)
        {
            return Blend(x, y, depth, Margin, land, marsh);
        }

        return depth > Margin + 6 && Field(3, x, y, 4) > 222 ? Sunk(MaterialId.Water, marsh, 2) : Cell.Bare(marsh, Base);
    }

    private Cell InsideAt(int x, int y, int room)
    {
        if (room >= 0 && _drowned[room] && _graph.Rooms[room].Inset(PoolInset).Contains(x, y))
        {
            return Sunk(MaterialId.Water, MaterialId.Flagstone, PoolDepth);
        }

        if (room >= 0 && Field(4, x, y, 3) > 212 && !IsUnderStatue(_graph.Rooms[room], x, y))
        {
            return _icy[room] ? Sunk(MaterialId.Ice, MaterialId.Flagstone, 1) : Sunk(MaterialId.Water, MaterialId.Flagstone, 2);
        }

        return Field(5, x, y, 3) > 185 ? Cell.Bare(MaterialId.Moss, Base) : Cell.Bare(MaterialId.Flagstone, Base);
    }

    /// <summary>Where the two statues of a dry room stand, by the far wall.</summary>
    private static ((int X, int Y) Left, (int X, int Y) Right) Statues(Box room) =>
        ((room.Left + (room.Width / 6), room.Top + StatueInset), (room.Right - (room.Width / 6), room.Top + StatueInset));

    /// <summary>Whether world Cell (x, y) lies under a statue of <paramref name="room"/>, where no puddle forms.</summary>
    private static bool IsUnderStatue(Box room, int x, int y)
    {
        var (left, right) = Statues(room);
        return Math.Abs(y - left.Y) <= StatueFoot && (Math.Abs(x - left.X) <= StatueFoot || Math.Abs(x - right.X) <= StatueFoot);
    }

    /// <summary>Two braziers either side of where each exit corridor leaves the crypt, just clear of its walls.</summary>
    private IEnumerable<(int X, int Y)> Doorways(Box area)
    {
        var edge = area.Inset(-Wall);
        const int Beside = Wall + 4;
        for (var x = edge.Left; x <= edge.Right; x++)
        {
            foreach (var y in (int[])[edge.Top, edge.Bottom])
            {
                if (IsExit(x, y) && !IsExit(x - 1, y))
                {
                    yield return (x - Beside, y);
                    yield return (x + Hall - 1 + Beside, y);
                }
            }
        }

        for (var y = edge.Top; y <= edge.Bottom; y++)
        {
            foreach (var x in (int[])[edge.Left, edge.Right])
            {
                if (IsExit(x, y) && !IsExit(x, y - 1))
                {
                    yield return (x, y - Beside);
                    yield return (x, y + Hall - 1 + Beside);
                }
            }
        }
    }

    private bool IsExit(int x, int y) => _graph.Classify(x, y, out _) == RoomPart.Inside;
}
