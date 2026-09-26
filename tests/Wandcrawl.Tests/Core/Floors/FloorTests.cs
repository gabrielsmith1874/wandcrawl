using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Tests.Core.Materials;

namespace Wandcrawl.Tests.Core.Floors;

public class FloorTests
{
    [Fact]
    public void Doors_start_closed_behind_a_slab_and_open_as_the_wizard_comes_up()
    {
        var (floor, layer) = Play(1);
        using var _ = layer;
        var plan = floor.Plan;
        var (x, y) = plan.ShapeOf(plan.Start).Center;
        floor.Update(layer, x, y);
        var door = plan.Rooms[plan.Start].Doors[0];
        var (dx, dy) = plan.Doors[door].Center;

        Assert.Equal(DoorState.Closed, floor.DoorAt(door));
        Assert.Equal(Floor.Slab, layer.At(dx, dy));
        Assert.True(FootingCatalog.Of(layer.At(dx, dy)).Impassable);

        var (fx, fy) = InFrom(plan.Doors[door], Floor.OpenReach + 1);
        floor.Update(layer, fx, fy);
        Assert.Equal(DoorState.Closed, floor.DoorAt(door));

        (fx, fy) = InFrom(plan.Doors[door], Floor.OpenReach);
        floor.Update(layer, fx, fy);
        Assert.Equal(DoorState.Open, floor.DoorAt(door));
        Assert.False(FootingCatalog.Of(layer.At(dx, dy)).Impassable);
    }

    [Fact]
    public void A_shut_door_across_a_chunk_edge_is_shut_in_the_chunk_without_its_middle()
    {
        var chunks = new FloorChunks(1, Content.Base);
        var (door, corner) = chunks.Plan(1).Doors
            .SelectMany((d, i) => new[] { (i, (X: d.Opening.Left, Y: d.Opening.Top)), (i, (X: d.Opening.Right, Y: d.Opening.Bottom)) }
                .Where(c => ChunkCoord.Of(c.Item2.X, c.Item2.Y) != ChunkCoord.Of(d.Center.X, d.Center.Y)))
            .First();
        var floor = new Floor(chunks.Plan(1), 1);
        using var layer = new MaterialLayer(1, new MaterialLayerOptions { ActiveWidth = 1, ActiveHeight = 1 }, chunks);
        layer.SetFocus(corner.X, corner.Y);
        Assert.NotEqual(Floor.Slab, layer.At(corner.X, corner.Y));

        floor.Update(layer, -1000, -1000);

        Assert.Equal(DoorState.Closed, floor.DoorAt(door));
        Assert.Equal(Floor.Slab, layer.At(corner.X, corner.Y));
    }

    [Fact]
    public void A_guarded_room_locks_its_doors_once_the_wizard_is_inside_and_opens_them_when_cleared()
    {
        var (floor, layer) = Play(2);
        using var _ = layer;
        var plan = floor.Plan;
        var start = plan.Rooms[plan.Start];
        var (x, y) = plan.ShapeOf(plan.Start).Center;
        var door = start.Doors[0];
        var (dx, dy) = plan.Doors[door].Center;
        floor.Update(layer, dx, dy);
        Assert.Equal(DoorState.Open, floor.DoorAt(door));

        floor.Guard(plan.Start);
        floor.Update(layer, dx, dy);
        Assert.Equal(DoorState.Open, floor.DoorAt(door));

        floor.Update(layer, x, y);
        Assert.All(start.Doors, d => Assert.Equal(DoorState.Locked, floor.DoorAt(d)));
        Assert.Equal(Floor.Slab, layer.At(dx, dy));

        floor.Update(layer, dx, dy + Toward(plan.Doors[door].Side, 4));
        Assert.Equal(DoorState.Locked, floor.DoorAt(door));

        floor.Clear(plan.Start);
        floor.Update(layer, x, y);
        Assert.All(start.Doors, d => Assert.Equal(DoorState.Open, floor.DoorAt(d)));
        Assert.False(FootingCatalog.Of(layer.At(dx, dy)).Impassable);
        Assert.False(floor.IsGuarded(plan.Start));
    }

    [Fact]
    public void A_shut_door_whose_chunk_was_regenerated_is_shut_again()
    {
        var (floor, layer) = Play(3);
        using var _ = layer;
        var plan = floor.Plan;
        var (x, y) = plan.ShapeOf(plan.Start).Center;
        floor.Update(layer, x, y);
        var opening = plan.Doors[plan.Rooms[plan.Start].Doors[0]].Opening;

        layer.Regenerate(opening.Left, opening.Top, opening.Right, opening.Bottom);
        Assert.NotEqual(Floor.Slab, layer.At(opening.Center.X, opening.Center.Y));
        floor.Update(layer, x, y);

        Assert.Equal(Floor.Slab, layer.At(opening.Center.X, opening.Center.Y));
    }

    [Fact]
    public void Entering_a_room_discovers_it_and_standing_on_the_exit_stairs_reaches_the_exit()
    {
        var (floor, layer) = Play(4);
        using var _ = layer;
        var plan = floor.Plan;
        var exit = plan.ShapeOf(plan.Exit);

        Assert.DoesNotContain(plan.Rooms, r => floor.IsDiscovered(r.Index));
        layer.SetFocus(exit.Center.X, exit.Center.Y);
        floor.Update(layer, exit.Center.X, exit.Center.Y);
        Assert.True(floor.IsDiscovered(plan.Exit));
        Assert.Equal(plan.Exit, floor.Current);
        Assert.False(floor.Reached);

        floor.Update(layer, exit.Landing.Center.X, exit.Landing.Center.Y);
        Assert.True(floor.Reached);
    }

    [Fact]
    public void Filling_writes_whole_cells_and_regenerating_puts_them_back()
    {
        using var layer = Layers.Flat(MaterialId.Flagstone);
        var slab = Cell.Bare(MaterialId.Stone, 90);

        layer.Fill(-3, -2, 4, 5, slab);

        Assert.Equal(slab, layer.At(-3, -2));
        Assert.Equal(slab, layer.At(4, 5));
        Assert.Equal(Cell.Bare(MaterialId.Flagstone, 50), layer.At(5, 5));
        layer.Regenerate(-3, -2, 4, 5);
        Assert.Equal(Cell.Bare(MaterialId.Flagstone, 50), layer.At(0, 0));
    }

    private static (Floor Floor, MaterialLayer Layer) Play(ulong seed)
    {
        var chunks = new FloorChunks(seed, Content.Base);
        var plan = chunks.Plan(1);
        var layer = new MaterialLayer(seed, new MaterialLayerOptions { ActiveWidth = 1024, ActiveHeight = 768 }, chunks);
        var (x, y) = plan.ShapeOf(plan.Start).Center;
        layer.SetFocus(x, y);
        return (new Floor(plan, 1), layer);
    }

    /// <summary>The Cell <paramref name="by"/> Cells into its Room from the inner edge of <paramref name="door"/>, across from its middle.</summary>
    private static (int X, int Y) InFrom(DoorPlan door, int by) => door.Side switch
    {
        Side.North => (door.Center.X, door.Opening.Bottom + by),
        Side.South => (door.Center.X, door.Opening.Top - by),
        Side.East => (door.Opening.Left - by, door.Center.Y),
        _ => (door.Opening.Right + by, door.Center.Y),
    };

    /// <summary>Cells <paramref name="by"/> from a Door on <paramref name="side"/> of its Room, into the Room, along the axis the Door faces.</summary>
    private static int Toward(Side side, int by) => side switch
    {
        Side.North => by,
        Side.South => -by,
        _ => 0,
    };
}
