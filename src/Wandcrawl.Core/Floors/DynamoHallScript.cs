using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// The Tempest Engine's hall, the arena of Floor 5's Boss Room: four masonry pillars round the middle to
/// shelter behind from its wheeling streams; a circuit of shallow water channels round them, charged in turn by
/// spark coils sunk along it, one after another round the hall, and kept full by springs at its corners, so an
/// enemy lured into a channel as the charge comes round is shocked; beds of sand by the walls for its bolts to
/// glaze into glass; braziers in the corners and torches along the north wall. Nothing in it glows pink, so its
/// Shots stand out.
/// </summary>
public sealed class DynamoHallScript : RoomScript
{
    private const int PillarHalf = 9;

    // How far the pillars stand from the middle, across and down.
    private const int PillarsAcross = 100;
    private const int PillarsDown = 60;

    // How far the circuit's channels run from the middle, across and down, and how wide they are.
    private const int CircuitAcross = 168;
    private const int CircuitDown = 98;
    private const int ChannelHalf = 5;

    // The coils round the circuit: one every this many ticks of the round, each firing a few ticks, reaching this far.
    private const int CoilEvery = 60;
    private const int CoilBurst = 3;
    private const int CoilRadius = 8;

    private readonly List<Box> _pillars = [];

    public DynamoHallScript(RoomShape shape)
        : base(shape)
    {
        var (cx, cy) = shape.Center;
        foreach (var (dx, dy) in (ReadOnlySpan<(int, int)>)[(-PillarsAcross, -PillarsDown), (PillarsAcross, -PillarsDown), (-PillarsAcross, PillarsDown), (PillarsAcross, PillarsDown)])
        {
            if (Fits(cx + dx, cy + dy, PillarHalf + 2))
            {
                _pillars.Add(Box.Around(cx + dx, cy + dy, cx + dx, cy + dy, PillarHalf));
            }
        }

        // Eight coils round the circuit, clockwise from its north-west corner, so the charge runs round the hall.
        ReadOnlySpan<(int X, int Y)> coils = [(-CircuitAcross, -CircuitDown), (-60, -CircuitDown), (60, -CircuitDown), (CircuitAcross, -CircuitDown), (CircuitAcross, CircuitDown), (60, CircuitDown), (-60, CircuitDown), (-CircuitAcross, CircuitDown)];
        var round = coils.Length * CoilEvery;
        for (var i = 0; i < coils.Length; i++)
        {
            var (x, y) = (cx + coils[i].X, cy + coils[i].Y);
            if (!IsClear(x, y) && Fits(x, y, CoilRadius))
            {
                Vents.Add(new Vent(x, y, MaterialId.Spark, round, i * CoilEvery, CoilBurst, CoilRadius));
            }
        }

        // Springs at the corners refill what the coils boil off.
        foreach (var i in (ReadOnlySpan<int>)[0, 3, 4, 7])
        {
            var (x, y) = (cx + coils[i].X, cy + coils[i].Y);
            Vents.Add(new Vent(x, y, MaterialId.Water, round, ((i * CoilEvery) + (round / 2)) % round, 60, 70));
        }

        AddCornerBraziers(24);
        AlongNorthWall(PropKind.Torch, 4, 0);
        Scatter(PropKind.Crack, 104, 44, 30, 4);
        Scatter(PropKind.Pebbles, 110, 30, 25, 2);
        Scatter(PropKind.Bones, 107, 64, 15, 3);
    }

    protected override Cell Interior(int x, int y)
    {
        foreach (var pillar in _pillars)
        {
            // Square, its crown a little higher than its plinth, so the edge reads from above.
            if (pillar.Contains(x, y))
            {
                return Cell.Bare(MaterialId.Masonry, pillar.Inset(2).Contains(x, y) ? WallTop : Raise(StructureScript.WallRise - 4));
            }
        }

        if (!IsClear(x, y))
        {
            var (cx, cy) = Shape.Center;
            var (dx, dy) = (Math.Abs(x - cx), Math.Abs(y - cy));
            var across = dx <= CircuitAcross + ChannelHalf && Math.Abs(dy - CircuitDown) <= ChannelHalf;
            var down = dy <= CircuitDown + ChannelHalf && Math.Abs(dx - CircuitAcross) <= ChannelHalf;
            if (across || down)
            {
                return Sunk(MaterialId.Water, MaterialId.Flagstone, 2);
            }

            if (NearWall(x, y, 16) && Field(23, x, y, 4) > 150)
            {
                return Cell.Bare(MaterialId.Sand, Base);
            }
        }

        return Cell.Bare(MaterialId.Flagstone, Base);
    }
}
