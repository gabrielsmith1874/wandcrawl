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

    // The props only one Room kind has.
    private static readonly (Type Kind, PropKind[] Own)[] Signatures =
    [
        (typeof(HallScript), [PropKind.Banner, PropKind.Rug]),
        (typeof(FloodedRoomScript), [PropKind.Reeds]),
        (typeof(OilStoreScript), [PropKind.Crates, PropKind.Barrel]),
        (typeof(PillaredCryptScript), [PropKind.Coffin, PropKind.Candles, PropKind.Urn]),
        (typeof(CaveScript), [PropKind.Stalagmite, PropKind.Mushrooms]),
        (typeof(BroodNestScript), [PropKind.EggSac, PropKind.Web]),
    ];

    public static TheoryData<ulong> Seeds => [1, 2, 3, 17, 99];

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Props_stay_off_the_lanes_the_middle_and_the_doorways_on_dry_open_floor(ulong seed)
    {
        foreach (var room in Rooms(seed))
        {
            var shape = room.Shape;
            var clear = Clear(shape);
            foreach (var prop in room.Props.Where(p => p.Kind != PropKind.Rug))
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
    public void Each_room_kind_has_its_own_props_and_no_other_kind_has_them()
    {
        var rooms = Enumerable.Range(1, 12).SelectMany(s => Rooms((ulong)s)).ToList();

        foreach (var (kind, own) in Signatures)
        {
            Assert.Contains(rooms, r => r.GetType() == kind && r.Props.Any(p => own.Contains(p.Kind)));
            Assert.DoesNotContain(rooms, r => r.GetType() != kind && r.Props.Any(p => own.Contains(p.Kind)));
        }

        Assert.All(rooms.OfType<HallScript>(), h => Assert.Contains(h.Props, p => p.Kind == PropKind.Torch));
    }

    private static IEnumerable<RoomScript> Rooms(ulong seed) => new FloorChunks(seed, Content.Base).Structures(1).OfType<RoomScript>();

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
