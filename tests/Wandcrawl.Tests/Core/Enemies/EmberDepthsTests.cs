using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Tests.Core.Materials;

namespace Wandcrawl.Tests.Core.Enemies;

public class EmberDepthsTests
{
    private static readonly Func<int, int, Cell?> Ash = (_, _) => Cell.Bare(MaterialId.Ash, 50);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_floor_rolls_only_its_own_enemy_kinds_and_every_one_of_them_turns_up(int depth)
    {
        var kinds = Content.Base.Enemies;
        var own = kinds.Handles.Where(h => kinds[h].Floor == depth && !kinds[h].IsBoss && !kinds.IsExcluded(h)).ToHashSet();
        var seen = new HashSet<EnemyKindId>();
        for (var seed = 1UL; seed <= 6; seed++)
        {
            var plan = FloorPlan.Generate(seed, Content.Base, depth);
            var floor = new Floor(plan, depth);
            using var layer = new MaterialLayer(1);
            var encounters = new EncounterSystem(default, layer, new Rng(seed));
            encounters.Begin(floor, Content.Base);
            seen.UnionWith(plan.Rooms.SelectMany(r => encounters.Roster(r.Index)).Where(k => !kinds[k].IsBoss));
        }

        Assert.Equal(3, own.Count);
        Assert.Equal(own.Select(k => k.Index).Order(), seen.Select(k => k.Index).Order());
    }

    [Fact]
    public void Floor_twos_enemy_kinds_share_no_kind_or_sprite_with_floor_ones()
    {
        var all = Content.Base.Enemies.All;
        var one = all.Where(k => k.Floor == 1).ToList();
        var two = all.Where(k => k.Floor == 2).ToList();

        Assert.Equal([EnemyKind.Cinderling, EnemyKind.SlagBrute, EnemyKind.AshWraith, EnemyKind.CinderColossus], two.Select(k => k.Id.Key));
        Assert.Empty(one.Select(k => k.Sprite).Intersect(two.Select(k => k.Sprite)));
    }

    [Fact]
    public void A_cinderling_weaves_from_side_to_side_as_it_closes_on_the_wizard_then_its_touch_hurts()
    {
        using var arena = new Arena();
        var cinderling = arena.Spawn(EnemyKind.Cinderling, -58, 0);
        var ys = new List<int>();
        for (var i = 0; i < 40; i++)
        {
            arena.Step();
            ys.Add(arena.World.Get<Position>(cinderling).Y);
        }

        Assert.True(ys.Max() > Position.SubCells && ys.Min() < -Position.SubCells, $"It kept to a line: y from {ys.Min()} to {ys.Max()}.");
        Assert.True(arena.World.Get<Position>(cinderling).CellX > -58 + 10, "It did not close in.");

        var ticks = 0;
        while (arena.WizardHealth.Points == 10)
        {
            Assert.True(++ticks < 400, "The cinderling never reached the Wizard.");
            arena.Step();
        }
    }

    [Fact]
    public void A_cinderling_burns_unhurt_and_sets_alight_the_ash_it_crosses()
    {
        using var arena = new Arena(Ash);
        var cinderling = arena.Spawn(EnemyKind.Cinderling, -58, -40);

        arena.Step(60);

        var body = arena.World.Get<Health>(cinderling);
        Assert.True(body.Burning > 0);
        Assert.Equal(Content.Base.Enemies[Arena.Kind(EnemyKind.Cinderling)].Health, body.Points);
        Assert.True(arena.Layer.CountActive(MaterialId.Fire) > 0, "No ash caught fire under it.");
    }

    [Fact]
    public void A_cinderling_in_water_is_put_out_while_it_stands_there_and_burns_again_once_out()
    {
        using var arena = new Arena((x, _) => x < -20 ? Cell.Bare(MaterialId.Water, 50) : null);
        var cinderling = arena.Spawn(EnemyKind.Cinderling, -58, 0);

        arena.Step(4);
        Assert.Equal(0, arena.World.Get<Health>(cinderling).Burning);

        var ticks = 0;
        while (arena.World.Get<Position>(cinderling).CellX < -16)
        {
            Assert.True(++ticks < 300, "The cinderling never left the water.");
            arena.Step();
        }

        arena.Step();
        Assert.True(arena.World.Get<Health>(cinderling).Burning > 0);
    }

    [Fact]
    public void A_slag_brute_heaves_behind_its_telegraph_then_lobs_burning_slag_that_hurts_the_wizard_where_it_stood()
    {
        using var arena = new Arena(Ash);
        var brute = arena.Spawn(EnemyKind.SlagBrute, -50, 0);
        var brain = (LobBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.SlagBrute)].Brain;
        arena.World.Get<Enemy>(brute).Cooldown = 1;

        arena.Step();
        Assert.Equal(LobBrain.Heave, arena.World.Get<Enemy>(brute).Phase);
        Assert.True(brain.Telegraph(arena.World.Get<Enemy>(brute)) >= 0);
        Assert.Empty(Lobs(arena.World));

        arena.Step(brain.Windup);
        var lobs = Lobs(arena.World);
        Assert.Equal(brain.Count, lobs.Count);
        Assert.All(lobs, l => Assert.Equal(MaterialId.Fire, l.Material));
        Assert.Contains(lobs, l => (l.ToX, l.ToY) == (0, 0) || (Math.Abs(l.ToX) < Position.SubCells && Math.Abs(l.ToY) < Position.SubCells));

        arena.Step(brain.Flight);
        Assert.Empty(Lobs(arena.World));
        Assert.True(arena.WizardHealth.Points < 10, "The slag landing on the Wizard did not hurt it.");
        Assert.True(arena.Layer.CountActive(MaterialId.Fire) > 0, "The slag set nothing alight.");
    }

    [Fact]
    public void An_ash_wraith_flares_behind_its_telegraph_then_bursts_a_whole_ring_of_shots_one_flying_at_the_wizard()
    {
        using var arena = new Arena();
        var wraith = arena.Spawn(EnemyKind.AshWraith, -50, 0);
        var brain = (PulseBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.AshWraith)].Brain;
        arena.World.Get<Enemy>(wraith).Cooldown = 1;

        arena.Step();
        var flaring = arena.World.Get<Enemy>(wraith);
        Assert.Equal(PulseBrain.Flare, flaring.Phase);
        Assert.Equal(brain.Shots, brain.RingAhead(flaring)?.Angles().Count());

        arena.Step(brain.Windup - 1);
        Assert.Empty(Shots(arena.World));
        arena.Step();

        var shots = Shots(arena.World);
        Assert.Equal(brain.Shots, shots.Count);
        Assert.Contains(shots, s => s.Vx > 0 && Math.Abs(s.Vy) * 8 < s.Vx);
        Assert.Equal(PulseBrain.Drift, arena.World.Get<Enemy>(wraith).Phase);
    }

    private static List<Lob> Lobs(World world)
    {
        var all = new List<Lob>();
        world.Query(new QueryDescription().WithAll<Lob>(), (ref Lob l) => all.Add(l));
        return all;
    }

    private static List<Shot> Shots(World world)
    {
        var all = new List<Shot>();
        world.Query(new QueryDescription().WithAll<Shot>(), (ref Shot s) => all.Add(s));
        return all;
    }
}
