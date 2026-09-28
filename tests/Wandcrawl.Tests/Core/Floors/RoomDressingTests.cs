using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;

namespace Wandcrawl.Tests.Core.Floors;

public class RoomDressingTests
{
    // How far each prop reaches round the Cell it stands on, as it is drawn; a wall-hung or corner prop is a point.
    private static readonly Dictionary<PropKind, int> Reach = new()
    {
        [PropKind.Brazier] = 0,
        [PropKind.Statue] = 3,
        [PropKind.Banner] = 0,
        [PropKind.Torch] = 0,
        [PropKind.Candles] = 2,
        [PropKind.Urn] = 3,
        [PropKind.Coffin] = 7,
        [PropKind.Barrel] = 4,
        [PropKind.Crates] = 7,
        [PropKind.Stalagmite] = 3,
        [PropKind.Mushrooms] = 2,
        [PropKind.Reeds] = 1,
        [PropKind.EggSac] = 7,
        [PropKind.Web] = 12,
        [PropKind.Bones] = 3,
        [PropKind.Crack] = 4,
        [PropKind.Pebbles] = 2,
        [PropKind.CobwebLeft] = 0,
        [PropKind.CobwebRight] = 0,
    };

    public static TheoryData<ulong> Seeds => [1, 2, 3, 17, 99];

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Props_stay_off_the_lanes_the_middle_and_the_doorways_on_dry_open_floor(ulong seed)
    {
        foreach (var room in Rooms(seed))
        {
            var shape = room.Shape;
            var clear = Clear(shape);
            // A rug lies flat; the Shop's Stall and Shopkeeper stand in its middle on purpose (ShopTests).
            foreach (var prop in room.Props.Where(p => p.Kind is not (PropKind.Rug or PropKind.Stall or PropKind.Shopkeeper)))
            {
                var box = Box.Around(prop.X, prop.Y, prop.X, prop.Y, Reach[prop.Kind]);
                Assert.False(clear.Exists(c => Overlap(box, c)), $"{prop} in {room.GetType().Name} stands in a lane or the middle.");
                Assert.False(shape.Doors.Any(d => Overlap(box, d.Opening.Inset(-4))), $"{prop} in {room.GetType().Name} stands in a doorway.");

                var cell = room.CellAt(prop.X, prop.Y, default);
                Assert.True(cell.IsBare && !FootingCatalog.Of(cell).Impassable && MaterialCatalog.Get(cell.Material).Phase == MaterialPhase.Solid, $"{prop} in {room.GetType().Name} stands on {cell.Material}.");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Props_that_stand_up_keep_apart(ulong seed)
    {
        foreach (var room in Rooms(seed))
        {
            var standing = room.Props.Where(p => p.Kind < PropKind.Bones).ToList();
            for (var i = 0; i < standing.Count; i++)
            {
                for (var j = i + 1; j < standing.Count; j++)
                {
                    var (a, b) = (standing[i], standing[j]);
                    Assert.True(Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) >= 6, $"{a} and {b} in {room.GetType().Name} crowd each other.");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Props_that_look_solid_stand_against_the_walls(ulong seed)
    {
        foreach (var room in Rooms(seed))
        {
            var inside = room.Shape.Inside;
            foreach (var prop in room.Props.Where(p => p.Kind is PropKind.Crates or PropKind.Barrel or PropKind.Coffin or PropKind.Stalagmite))
            {
                var fromWall = Math.Min(Math.Min(prop.X - inside.Left, inside.Right - prop.X), Math.Min(prop.Y - inside.Top, inside.Bottom - prop.Y));
                Assert.True(fromWall < (prop.Kind == PropKind.Stalagmite ? 40 : 22), $"{prop} in {room.GetType().Name} stands {fromWall} Cells from the walls.");
            }
        }
    }

    [Fact]
    public void The_brood_nest_alone_has_eggs_and_silk_and_a_mapped_room_only_the_props_its_map_marks()
    {
        var rooms = Enumerable.Range(1, 12).SelectMany(s => Rooms((ulong)s)).ToList();
        PropKind[] nest = [PropKind.EggSac, PropKind.Web];

        Assert.All(rooms.OfType<BroodNestScript>(), r => Assert.Contains(r.Props, p => nest.Contains(p.Kind)));
        Assert.DoesNotContain(rooms, r => r is not BroodNestScript && r.Props.Any(p => nest.Contains(p.Kind)));
        foreach (var room in rooms.OfType<MappedRoomScript>())
        {
            var rows = room.Map.Rows();
            foreach (var prop in room.Props)
            {
                var glyph = rows[(prop.Y - room.Shape.Inside.Top) / RoomMap.Glyph][(prop.X - room.Shape.Inside.Left) / RoomMap.Glyph];
                Assert.Equal(prop.Kind == PropKind.Statue ? 'S' : 'B', glyph);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Breakables_stand_by_the_walls_off_the_lanes_and_doorways_on_dry_open_floor_clear_of_props(ulong seed)
    {
        foreach (var room in Rooms(seed))
        {
            var (shape, clear) = (room.Shape, Clear(room.Shape));
            Assert.InRange(room.Breakables.Count, 0, RoomScript.MostBreakables);
            foreach (var (breakable, x, y) in room.Breakables)
            {
                var box = Box.Around(x, y, x, y, Reach[breakable.Look]);
                Assert.False(clear.Exists(c => Overlap(box, c)), $"{breakable} at ({x}, {y}) in {room.GetType().Name} stands in a lane or the middle.");
                Assert.False(shape.Doors.Any(d => Overlap(box, d.Opening.Inset(-4))), $"{breakable} at ({x}, {y}) in {room.GetType().Name} stands in a doorway.");
                var fromWall = Math.Min(Math.Min(x - shape.Inside.Left, shape.Inside.Right - x), Math.Min(y - shape.Inside.Top, shape.Inside.Bottom - y));
                Assert.True(fromWall < 22, $"{breakable} at ({x}, {y}) in {room.GetType().Name} stands {fromWall} Cells from the walls.");

                var cell = room.CellAt(x, y, default);
                Assert.True(cell.IsBare && !FootingCatalog.Of(cell).Impassable && MaterialCatalog.Get(cell.Material).Phase == MaterialPhase.Solid, $"{breakable} in {room.GetType().Name} stands on {cell.Material}.");
                Assert.DoesNotContain(room.Props, p => p.Kind < PropKind.Bones && Math.Max(Math.Abs(p.X - x), Math.Abs(p.Y - y)) < 6);
                Assert.DoesNotContain(room.Breakables, o => o != (breakable, x, y) && Math.Max(Math.Abs(o.X - x), Math.Abs(o.Y - y)) < 6);
            }
        }
    }

    [Fact]
    public void Mapped_rooms_stand_breakables_and_a_bosss_arena_none()
    {
        var rooms = Enumerable.Range(1, 12).SelectMany(s => Rooms((ulong)s)).ToList();
        var mapped = rooms.OfType<MappedRoomScript>().ToList();

        Assert.All(rooms.Where(r => r is not MappedRoomScript), r => Assert.Empty(r.Breakables));
        Assert.True(mapped.Count(r => r.Breakables.Count > 0) * 4 >= mapped.Count * 3, "Most mapped Rooms stand no Breakables.");
        Assert.Contains(mapped, r => r.Breakables.Any(b => b.Breakable.Spill == MaterialId.Oil));
    }

    [Fact]
    public void A_rooms_breakables_are_the_same_every_time_it_is_built()
    {
        static List<string> All(ulong seed) => [.. Rooms(seed).SelectMany(r => r.Breakables.Select(b => b.ToString()))];

        Assert.Equal(All(5), All(5));
    }

    private static IEnumerable<RoomScript> Rooms(ulong seed)
    {
        var chunks = new FloorChunks(seed, Content.Base);
        return chunks.Structures(1).Concat(chunks.Structures(2)).OfType<RoomScript>();
    }

    // The lanes from the middle to each Door and the middle itself, which dressing must leave clear.
    private static List<Box> Clear(RoomShape shape)
    {
        var (cx, cy) = shape.Center;
        var clear = new List<Box> { Box.Around(cx, cy, cx, cy, RoomShape.MiddleHalf) };
        foreach (var door in shape.Doors)
        {
            var (middle, turn, mouth) = shape.Way(door);
            clear.Add(Box.Around(middle.X, middle.Y, turn.X, turn.Y, RoomShape.LaneHalf));
            clear.Add(Box.Around(turn.X, turn.Y, mouth.X, mouth.Y, RoomShape.LaneHalf));
        }

        return clear;
    }

    private static bool Overlap(Box a, Box b) => a.Left <= b.Right && a.Right >= b.Left && a.Top <= b.Bottom && a.Bottom >= b.Top;
}
