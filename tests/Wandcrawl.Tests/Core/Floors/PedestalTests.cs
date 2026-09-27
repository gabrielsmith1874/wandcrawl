using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Floors;

public class PedestalTests
{
    public static TheoryData<ulong> Seeds => [1, 2, 3, 17, 99];

    [Theory]
    [MemberData(nameof(Seeds))]
    public void A_floor_holds_its_pedestals_in_different_rooms_neither_start_nor_exit_in_the_clear_middle(ulong seed)
    {
        var plan = FloorPlan.Generate(seed, Content.Base, depth: 1);

        var pedestals = Pedestal.Of(plan, Content.Base.Spells);

        Assert.Equal(Pedestal.PerFloor, pedestals.Count);
        Assert.Equal(pedestals.Count, pedestals.Select(p => p.Room).Distinct().Count());
        Assert.All(pedestals, p =>
        {
            Assert.NotEqual(plan.Start, p.Room);
            Assert.NotEqual(plan.Exit, p.Room);
            var (cx, cy) = plan.ShapeOf(p.Room).Center;
            Assert.InRange(p.X, cx - RoomShape.MiddleHalf, cx + RoomShape.MiddleHalf);
            Assert.InRange(p.Y, cy - RoomShape.MiddleHalf, cy + RoomShape.MiddleHalf);
            Assert.NotEqual((cx, cy), (p.X, p.Y));
        });
    }

    [Fact]
    public void Pedestals_are_a_pure_function_of_the_floor_and_vary_between_floors()
    {
        var first = Pedestal.Of(FloorPlan.Generate(1, Content.Base, depth: 1), Content.Base.Spells);

        Assert.Equal(first, Pedestal.Of(FloorPlan.Generate(1, Content.Base, depth: 1), Content.Base.Spells));
        var others = new ulong[] { 2, 3, 4, 5 }.Select(s => Pedestal.Of(FloorPlan.Generate(s, Content.Base, depth: 1), Content.Base.Spells));
        Assert.Contains(others, o => !o.Select(p => p.Spell).SequenceEqual(first.Select(p => p.Spell)));
    }

    [Fact]
    public void A_spell_excluded_from_random_pools_is_never_found()
    {
        var content = new ContentBuilder().Add("only-bolts", new OnlySparkBolts()).Build();
        var bolt = content.Spells.HandleOf(NamespacedId.Of(BaseSpells.SparkBolt));

        var found = Enumerable.Range(1, 20).SelectMany(s => Pedestal.Of(FloorPlan.Generate((ulong)s, content, depth: 1), content.Spells));

        Assert.All(found, p => Assert.Equal(bolt, p.Spell));
    }

    private sealed class OnlySparkBolts : IMod
    {
        public void Register(ModBuilder builder)
        {
            foreach (var name in BaseSpells.Names.Where(n => n != BaseSpells.SparkBolt))
            {
                builder.Content.Spells.Exclude(NamespacedId.Of(name));
            }
        }
    }
}
