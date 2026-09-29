using Arch.Core;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Core.Enemies;
using static Wandcrawl.Tests.Core.Wands.ExampleSpells;

namespace Wandcrawl.Tests.Core.Floors;

/// <summary>The Shop: one quiet Room of every Floor, selling two Spells, a Wand Upgrade and a Heart for Gold.</summary>
public sealed class ShopTests : IDisposable
{
    public static TheoryData<ulong> Seeds => [1, 2, 3, 17, 99];

    private readonly Run _run = new(1, Loaded);
    private readonly Entity _wizard;

    public ShopTests()
    {
        _run.Register<Position>();
        _run.Register<Purse>();
        _run.Register<Health>();
        _run.Register<Ware>();
        _wizard = _run.World.Create(Position.FromCells(0, 0), new Purse(0), new Health(6, 10));
    }

    public void Dispose() => _run.Dispose();

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Every_floor_has_one_shop_neither_start_nor_exit_and_no_other_room_of_its_kind(ulong seed)
    {
        var shop = Content.Base.RoomKinds.HandleOf(NamespacedId.Of(RoomKind.Shop));
        for (var depth = 1; depth <= Content.Base.LastFloor; depth++)
        {
            var plan = FloorPlan.Generate(seed, Content.Base, depth);

            Assert.NotEqual(plan.Start, plan.Shop);
            Assert.NotEqual(plan.Exit, plan.Shop);
            Assert.Equal(plan.Shop, Assert.Single(plan.Rooms, r => r.Kind == shop).Index);
            Assert.True(Content.Base.RoomKinds[shop].Quiet);
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void No_pedestal_stands_in_the_shop(ulong seed)
    {
        var plan = FloorPlan.Generate(seed, Content.Base, depth: 1);

        Assert.DoesNotContain(Pedestal.Of(plan, Content.Base.Spells), p => p.Room == plan.Shop);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void The_shop_stocks_two_spells_a_wand_upgrade_and_a_heart_in_its_clear_middle(ulong seed)
    {
        var plan = FloorPlan.Generate(seed, Content.Base, depth: 1);

        var stock = Shop.Of(plan, Content.Base.Spells, Content.Base.WandUpgrades, BaseSpells.StartingStats);

        Assert.Equal(Shop.Spells, stock.Count(s => s.Ware is { Spell: not null, Heal: 0 }));
        Assert.Single(stock, s => s.Ware is { Upgrade: not null, Spell: null, Heal: 0, Price: Shop.UpgradePrice });
        Ware[] without = [.. Shop.Of(plan, Content.Base.Spells).Select(s => s.Ware)];
        Ware[] with = [.. stock.Select(s => s.Ware).Where(w => w.Upgrade is null)];
        Assert.Equal(without, with);
        Assert.Single(stock, s => s.Ware is { Spell: null, Heal: Shop.HeartPoints });
        Assert.All(stock, s => Assert.True(s.Ware.Price > 0));
        var (cx, cy) = plan.ShapeOf(plan.Shop).Center;
        Assert.All(stock, s =>
        {
            Assert.InRange(s.X, cx - RoomShape.MiddleHalf, cx + RoomShape.MiddleHalf);
            Assert.InRange(s.Y, cy - RoomShape.MiddleHalf, cy + RoomShape.MiddleHalf);
        });
        Assert.Equal(stock.Count, stock.Select(s => s.X).Distinct().Count());
        Assert.Equal(stock, Shop.Of(FloorPlan.Generate(seed, Content.Base, depth: 1), Content.Base.Spells, Content.Base.WandUpgrades, BaseSpells.StartingStats));
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void The_wares_lie_on_the_stall_and_the_shopkeeper_cowers_behind_it_between_two_of_them(ulong seed)
    {
        var chunks = new FloorChunks(seed, Content.Base);
        var plan = chunks.Plan(1);
        var shop = Assert.Single(chunks.Structures(1).OfType<ShopScript>());
        var stall = Assert.Single(shop.Props, p => p.Kind == PropKind.Stall);
        var keeper = Assert.Single(shop.Props, p => p.Kind == PropKind.Shopkeeper);
        var wares = Shop.Of(plan, Content.Base.Spells, Content.Base.WandUpgrades, BaseSpells.StartingStats);

        Assert.Equal(Shop.Wares, wares.Count);

        Assert.Equal(plan.ShapeOf(plan.Shop).Center.X, stall.X);
        Assert.All(wares, w =>
        {
            Assert.Equal(stall.Y, w.Y);
            Assert.InRange(w.X, stall.X - Shop.Span, stall.X + Shop.Span);
        });
        Assert.True(keeper.Y < stall.Y, "The Shopkeeper is not behind the Stall.");
        Assert.DoesNotContain(wares, w => Math.Abs(w.X - keeper.X) < 8);
    }

    [Fact]
    public void Walking_up_to_a_spell_with_gold_enough_buys_it_into_the_wand()
    {
        var wand = Seeded(Stats with { Capacity = 3 }, 1, "spark-bolt");
        var shop = Start(wand);
        Pay(50);
        ShopSystem.Lay(_run.World, Position.FromCells(40, 0), new Ware(Spell("free-bolt"), 0, 30));

        _run.Step(0, default);
        Assert.Equal(1, Wares());

        WalkTo(40 - Ware.Reach, 0);
        _run.Step(1, default);

        Assert.Equal(0, Wares());
        Assert.Equal(Spell("free-bolt"), wand.Places[1]);
        Assert.Equal(20, Gold());
        Assert.Single(shop.Bought);
    }

    [Fact]
    public void Too_little_gold_leaves_the_ware_and_refuses_once_on_coming_up_to_it()
    {
        var wand = Seeded(Stats with { Capacity = 3 }, 1, "spark-bolt");
        var shop = Start(wand);
        Pay(29);
        ShopSystem.Lay(_run.World, Position.FromCells(0, 0), new Ware(Spell("free-bolt"), 0, 30));

        _run.Step(0, default);
        Assert.True(shop.Refused);
        _run.Step(1, default);
        Assert.False(shop.Refused);

        Assert.Equal(1, Wares());
        Assert.Equal(29, Gold());
        Assert.Null(wand.Places[1]);
        Assert.Empty(shop.Bought);
    }

    [Fact]
    public void A_full_wand_refuses_a_spell_and_keeps_the_gold()
    {
        var wand = Seeded(Stats with { Capacity = 1, Sockets = 1 }, 1, "spark-bolt+damage-plus");
        var shop = Start(wand);
        Pay(50);
        ShopSystem.Lay(_run.World, Position.FromCells(0, 0), new Ware(Spell("trigger"), 0, 30));

        _run.Step(0, default);

        Assert.True(shop.Refused);
        Assert.Equal(1, Wares());
        Assert.Equal(50, Gold());
    }

    [Fact]
    public void A_heart_heals_one_heart_and_is_refused_at_full_health()
    {
        var shop = Start(Seeded(Stats, 1, "spark-bolt"));
        Pay(40);
        ShopSystem.Lay(_run.World, Position.FromCells(0, 0), new Ware(null, Shop.HeartPoints, 15));
        ShopSystem.Lay(_run.World, Position.FromCells(3, 0), new Ware(null, Shop.HeartPoints, 15));
        _run.World.Get<Health>(_wizard).Points = 9;

        _run.Step(0, default);

        // The first Heart fills the Wizard to full, so the second is refused.
        Assert.Equal(10, _run.World.Get<Health>(_wizard).Points);
        Assert.Equal(25, Gold());
        Assert.Equal(1, Wares());
        Assert.True(shop.Refused);
    }

    [Fact]
    public void In_the_floor_scene_the_shop_is_safe_and_sells_its_spells_for_gold()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var plan = scene.Floor.Plan;
        Assert.False(scene.Floor.IsGuarded(plan.Shop));
        Assert.Empty(scene.Encounters.Roster(plan.Shop));

        var (x, y, ware) = Shop.Of(plan, Content.Base.Spells, Content.Base.WandUpgrades, scene.Wand.Stats).First(s => s.Ware.Spell is not null);
        var wizard = EncounterTests.Wizard(scene.World);
        scene.World.Get<Purse>(wizard) = new Purse(ware.Price + 5);
        scene.Layer.SetFocus(x, y);
        scene.World.Get<Position>(wizard) = Position.FromCells(x, y);
        var held = scene.Wand.Slots.Count(s => s == ware.Spell);
        host.Step();

        var heard = new List<CueEvent>();
        scene.Cues.TakeInto(heard);
        Assert.Equal(held + 1, scene.Wand.Slots.Count(s => s == ware.Spell));
        Assert.Equal(5, scene.Gold);
        Assert.Contains(heard, e => e.Cue == SoundCue.Buy);
    }

    [Fact]
    public void A_wand_upgrade_bought_changes_the_wand_stats_and_one_that_changes_nothing_is_refused()
    {
        using var run = new Run(1, Content.Base);
        run.Register<Position>();
        run.Register<Purse>();
        run.Register<Health>();
        run.Register<Ware>();
        var wizard = run.World.Create(Position.FromCells(0, 0), new Purse(100), new Health(10, 10));
        var wand = BaseSpells.StartingWand(Content.Base, new Rng(1));
        var shop = new ShopSystem(wizard, wand);
        run.Add(shop);
        var upgrades = Content.Base.WandUpgrades;
        var socket = upgrades.HandleOf(NamespacedId.Of(WandUpgrade.SocketPlus));
        var capacity = upgrades.HandleOf(NamespacedId.Of(WandUpgrade.CapacityPlus));
        ShopSystem.Lay(run.World, Position.FromCells(0, 0), new Ware(null, 0, Shop.UpgradePrice) { Upgrade = socket });
        ShopSystem.Lay(run.World, Position.FromCells(2, 0), new Ware(null, 0, 0) { Upgrade = capacity });

        run.Step(0, default);

        Assert.Equal(BaseSpells.StartingStats with { Sockets = 2, Capacity = 6 }, wand.Stats);
        Assert.Equal(6, wand.Places.Count);
        Assert.Equal(100 - Shop.UpgradePrice, run.World.Get<Purse>(wizard).Gold);
        Assert.Equal(2, shop.Bought.Count);

        wand.Upgrade(wand.Stats with { Sockets = global::Wandcrawl.Core.Wands.Wand.MaxSockets });
        ShopSystem.Lay(run.World, Position.FromCells(0, 0), new Ware(null, 0, 0) { Upgrade = socket });
        run.Step(1, default);
        Assert.True(shop.Refused);
        Assert.Equal(1, run.World.CountEntities(ShopSystem.Stocked));
    }

    [Fact]
    public void A_wand_upgrade_is_rolled_only_from_those_that_still_change_the_wand()
    {
        var upgrades = Content.Base.WandUpgrades;
        var most = BaseSpells.StartingStats with { Sockets = global::Wandcrawl.Core.Wands.Wand.MaxSockets, Capacity = WandUpgrade.MostCapacity, SpellsPerCast = WandUpgrade.MostSpellsPerCast, RechargeTime = 0 };

        for (ulong seed = 0; seed < 40; seed++)
        {
            var rolled = Shop.Roll(upgrades, most, new Rng(seed));
            Assert.NotNull(rolled);
            Assert.Contains(upgrades[rolled.Value].Id.Name, (string[])[WandUpgrade.ManaPlus, WandUpgrade.ChargePlus]);
        }
    }

    private ShopSystem Start(Wand wand)
    {
        var system = new ShopSystem(_wizard, wand);
        _run.Add(system);
        return system;
    }

    private void Pay(int gold) => _run.World.Get<Purse>(_wizard) = new Purse(gold);

    private int Gold() => _run.World.Get<Purse>(_wizard).Gold;

    private void WalkTo(int x, int y) => _run.World.Get<Position>(_wizard) = Position.FromCells(x, y);

    private int Wares() => _run.World.CountEntities(ShopSystem.Stocked);
}
