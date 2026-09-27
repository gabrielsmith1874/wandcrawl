using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Enemies;

public class BlightGardensTests
{
    private static BloomBrain Bloom => (BloomBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.HollowBloom)].Brain;

    [Fact]
    public void Floor_sixs_enemy_kinds_share_no_kind_or_sprite_with_a_shallower_floors()
    {
        var all = Content.Base.Enemies.All;
        var six = all.Where(k => k.Floor == 6).ToList();

        Assert.Equal([EnemyKind.Puffball, EnemyKind.Thornvine, EnemyKind.Husk, EnemyKind.HollowBloom], six.Select(k => k.Id.Key));
        Assert.Empty(all.Where(k => k.Floor < 6).Select(k => k.Sprite).Intersect(six.Select(k => k.Sprite)));
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    public void The_exit_room_of_floor_6_is_the_blight_garden_guarded_by_the_hollow_bloom_alone(ulong seed)
    {
        using var scene = new FloorScene(seed, Content.Base, deck: BaseSpells.StartingDeck, depth: 6);
        var plan = scene.Floor.Plan;

        Assert.Equal([Arena.Kind(EnemyKind.HollowBloom)], scene.Encounters.Roster(plan.Exit));
        Assert.Equal(RoomKind.BlightGarden, Content.Base.RoomKinds[plan.Rooms[plan.Exit].Kind].Id.Key);
    }

    [Fact]
    public void A_puffball_swells_by_the_wizard_then_bursts_hurting_it_and_leaving_spore_gas()
    {
        using var arena = new Arena();
        var puffball = arena.Spawn(EnemyKind.Puffball, -30, 0);
        var ticks = 0;
        while (arena.World.IsAlive(puffball))
        {
            Assert.True(++ticks < 300, "The puffball never burst.");
            arena.Step();
        }

        arena.Step();
        Assert.True(arena.WizardHealth.Points < 10, "The burst did not hurt the Wizard beside it.");
        Assert.True(arena.Layer.CountActive(MaterialId.Gas) > 0, "The burst left no spore gas.");
    }

    [Fact]
    public void A_puffball_slain_leaves_its_spores_harmlessly_granting_the_wizard_no_grace()
    {
        using var arena = new Arena();
        var puffball = arena.Spawn(EnemyKind.Puffball, -3, 0);
        arena.World.Get<Enemy>(puffball).Phase = BurstBrain.Swell;
        arena.World.Get<Enemy>(puffball).Timer = 1_000;
        arena.World.Get<Health>(puffball).Points = 0;

        arena.Step(3);

        Assert.False(arena.World.IsAlive(puffball));
        Assert.True(arena.Layer.CountActive(MaterialId.Gas) > 0, "The slain puffball left no spores.");
        Assert.Equal((10, 0), (arena.WizardHealth.Points, arena.WizardHealth.Grace));
    }

    [Theory]
    [InlineData(MaterialId.Moss, true)]
    [InlineData(MaterialId.Grass, true)]
    [InlineData(MaterialId.Flagstone, false)]
    [InlineData(MaterialId.Ash, false)]
    public void A_rooted_thornvine_heals_only_on_moss_or_grass(MaterialId ground, bool heals)
    {
        using var arena = new Arena((x, y) => x < 0 ? Cell.Bare(ground, 50) : null);
        var vine = Rooted(arena, -40, 0);
        arena.World.Get<Health>(vine).Points = 5;

        arena.Step(200);

        Assert.Equal(heals, arena.World.Get<Health>(vine).Points > 5);
    }

    [Fact]
    public void A_burning_thornvine_does_not_heal_on_moss()
    {
        using var arena = new Arena((x, y) => x < 0 ? Cell.Bare(MaterialId.Moss, 50) : null);
        var vine = Rooted(arena, -40, 0);
        ref var health = ref arena.World.Get<Health>(vine);
        (health.Points, health.Burning) = (20, 10_000);

        arena.Step(100);

        Assert.True(arena.World.Get<Health>(vine).Points < 20, "It healed while burning.");
    }

    [Fact]
    public void A_rooted_thornvine_is_not_pushed_by_the_enemies_crowding_it()
    {
        using var arena = new Arena();
        var vine = Rooted(arena, -40, 0);
        var chaser = arena.Spawn(EnemyKind.Chaser, -40, 1);
        arena.World.Get<Health>(chaser).Points = 1_000;

        arena.Step(30);

        Assert.Equal(Position.FromCells(-40, 0), arena.World.Get<Position>(vine));
    }

    [Fact]
    public void A_rooted_thornvine_rattles_then_fires_its_fans_of_thorns_at_the_wizard()
    {
        using var arena = new Arena();
        var brain = (RootBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.Thornvine)].Brain;
        var vine = Rooted(arena, -60, 0);
        arena.World.Get<Enemy>(vine).Cooldown = 1;

        arena.Step();
        Assert.Equal(RootBrain.Rattle, arena.World.Get<Enemy>(vine).Phase);
        arena.Step(brain.Windup + (brain.Fans * brain.FanEvery));

        var shots = new List<Shot>();
        arena.World.Query(new QueryDescription().WithAll<Shot>(), (ref Shot s) => shots.Add(s));
        Assert.Equal(brain.Fans * brain.FanShots, shots.Count);
        Assert.All(shots, s => Assert.True(s.Vx > 0, "A thorn flew away from the Wizard."));
    }

    [Fact]
    public void A_husk_slain_while_not_burning_falls_and_rises_once_with_half_its_health()
    {
        using var arena = new Arena();
        var husk = arena.Spawn(EnemyKind.Husk, -60, 0);
        var max = arena.World.Get<Health>(husk).Max;
        arena.World.Get<Health>(husk).Points = 0;

        arena.Step();
        Assert.True(arena.World.IsAlive(husk), "The husk was slain outright.");
        Assert.Equal((Enemy.Spawning, true, max / 2), (arena.World.Get<Enemy>(husk).Phase, arena.World.Get<Enemy>(husk).Risen, arena.World.Get<Health>(husk).Points));

        arena.Step(HealthSystem.RiseAgainTicks);
        Assert.True(arena.World.Get<Enemy>(husk).Active, "The husk never rose again.");

        arena.World.Get<Health>(husk).Points = 0;
        arena.Step();
        Assert.False(arena.World.IsAlive(husk), "The husk rose a second time.");
    }

    [Fact]
    public void A_husk_slain_while_burning_stays_down()
    {
        using var arena = new Arena();
        var husk = arena.Spawn(EnemyKind.Husk, -60, 0);
        ref var health = ref arena.World.Get<Health>(husk);
        (health.Points, health.Burning) = (0, 50);

        arena.Step();

        Assert.False(arena.World.IsAlive(husk));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    public void The_hollow_bloom_heals_by_every_thornvine_alive_in_its_room(int vines, int perHeal)
    {
        using var arena = new Arena();
        var boss = Resting(arena);
        for (var i = 0; i < vines; i++)
        {
            Rooted(arena, -60, 30 * (i + 1));
        }

        arena.World.Get<Health>(boss).Points = 100;
        arena.Step(HealthSystem.TetherEvery * 3);

        Assert.Equal(100 + (3 * perHeal), arena.World.Get<Health>(boss).Points);
    }

    [Fact]
    public void The_hollow_bloom_never_moves()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.HollowBloom, -40, 0);

        arena.Step(400);

        Assert.Equal(Position.FromCells(-40, 0), arena.World.Get<Position>(boss));
    }

    [Fact]
    public void The_hollow_blooms_petals_come_in_rings_each_with_lanes_turned_on_from_the_last()
    {
        using var arena = new Arena();
        var boss = Resting(arena);
        arena.World.Get<Enemy>(boss).Cooldown = 1;

        arena.Step();
        Assert.Equal(BloomBrain.Open, arena.World.Get<Enemy>(boss).Phase);
        var rings = new List<List<Shot>>();
        for (var t = 0; t < Bloom.OpenTicks + (Bloom.Rings * Bloom.RingEvery); t++)
        {
            var before = Count(arena.World);
            arena.Step();
            var fired = new List<Shot>();
            if (Count(arena.World) > before)
            {
                arena.World.Query(new QueryDescription().WithAll<Shot>(), (ref Shot s) => fired.Add(s));
                rings.Add(fired);
            }

            arena.World.Destroy(new QueryDescription().WithAll<Shot>());
        }

        // Each lane leaves out three petals.
        var each = Bloom.Petals - (3 * Bloom.Gaps);
        Assert.Equal(Bloom.Rings, rings.Count);
        Assert.All(rings, r => Assert.Equal(each, r.Count));
        Assert.NotEqual(Directions(rings[0]), Directions(rings[1]));
    }

    [Fact]
    public void A_ring_with_several_lanes_leaves_out_the_shots_of_each()
    {
        const int Whole = Turns.Whole;
        var ring = new RingOfShots(20, 0, 0, Whole * 3 / 20, 1, 1, Gaps: 3);
        var angles = ring.Angles().ToList();

        Assert.Equal(20 - 9, angles.Count);
        foreach (var lane in (int[])[0, Whole / 3, Whole * 2 / 3])
        {
            Assert.DoesNotContain(angles, a => Math.Min(Math.Abs(a - lane), Whole - Math.Abs(a - lane)) * 2 < Whole * 3 / 20);
        }
    }

    [Fact]
    public void A_harmless_lob_landing_on_the_wizard_grants_it_no_grace()
    {
        using var arena = new Arena();
        arena.World.Create(Position.FromCells(0, 0), new Lob(0, 0, 1, MaterialId.Gas, 10, 0));

        arena.Step();

        Assert.Equal((10, 0), (arena.WizardHealth.Points, arena.WizardHealth.Grace));
    }

    private static Entity Rooted(Arena arena, int x, int y)
    {
        var vine = arena.Spawn(EnemyKind.Thornvine, x, y);
        ref var enemy = ref arena.World.Get<Enemy>(vine);
        (enemy.Phase, enemy.Round, enemy.Cooldown) = (RootBrain.Root, 100_000, 100_000);
        return vine;
    }

    private static Entity Resting(Arena arena)
    {
        var boss = arena.Spawn(EnemyKind.HollowBloom, -40, 0);
        arena.World.Get<Enemy>(boss).Cooldown = 100_000;
        return boss;
    }

    private static int Count(World world) => world.CountEntities(new QueryDescription().WithAll<Shot>());

    private static HashSet<(int, int)> Directions(List<Shot> shots) => [.. shots.Select(s => (Math.Sign(s.Vx) * 8 * s.Vx / Math.Max(1, Math.Abs(s.Vx) + Math.Abs(s.Vy)), Math.Sign(s.Vy) * 8 * s.Vy / Math.Max(1, Math.Abs(s.Vx) + Math.Abs(s.Vy))))];
}
