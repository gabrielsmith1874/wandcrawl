using Arch.Core;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Enemies;

public class PharaohTests
{
    private static EnemyKindId Pharaoh => Arena.Kind(EnemyKind.HollowPharaoh);

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void The_exit_room_of_floor_4_is_the_pharaohs_vault_guarded_by_the_hollow_pharaoh_alone(ulong seed)
    {
        using var scene = new FloorScene(seed, Content.Base, deck: BaseSpells.StartingDeck, depth: 4);
        var plan = scene.Floor.Plan;

        Assert.Equal(4, scene.Floor.Depth);
        Assert.Equal([Pharaoh], scene.Encounters.Roster(plan.Exit));
        Assert.Equal(RoomKind.PharaohsVault, Content.Base.RoomKinds[plan.Rooms[plan.Exit].Kind].Id.Key);
        foreach (var room in plan.Rooms.Where(r => r.Index != plan.Exit))
        {
            Assert.DoesNotContain(scene.Encounters.Roster(room.Index), k => Content.Base.Enemies[k].IsBoss);
        }
    }

    [Fact]
    public void Sinking_in_the_vault_the_pharaoh_bursts_up_on_the_sand_nearest_the_wizard()
    {
        using var host = new SimulationHost(new FloorScene(2, Content.Base, deck: BaseSpells.StartingDeck, depth: 4));
        var scene = (FloorScene)host.Scene;
        BossTests.IntoBossRoom(host, scene);
        host.Run(Content.Base.Enemies[Pharaoh].RiseTicks);
        var boss = Boss(scene.World);
        var brain = (PharaohBrain)Content.Base.Enemies[Pharaoh].Brain;
        ref var enemy = ref scene.World.Get<Enemy>(boss);
        (enemy.Round, enemy.Cooldown) = (1, 1);

        var surfaced = false;
        for (var i = 0; i < brain.SinkTicks + brain.SwimTicks + 5 && !surfaced; i++)
        {
            var was = brain.Buried(scene.World.Get<Enemy>(boss));
            host.Step();
            surfaced = was && !brain.Buried(scene.World.Get<Enemy>(boss));
        }

        Assert.True(surfaced, "It never burst up.");
        var at = scene.World.Get<Position>(boss);
        var wizard = scene.WizardPosition;
        Assert.True(scene.Layer.TryGetCell(at.CellX, at.CellY, out var under) && EnemyBrain.Burrowable(under.Material), "It burst up off the sand.");
        Assert.True(Math.Abs(at.CellX - wizard.CellX) + Math.Abs(at.CellY - wizard.CellY) < 48, "It burst up far from the Wizard.");
    }

    [Fact]
    public void A_fight_in_the_vault_is_the_same_on_any_worker_count()
    {
        using var one = new SimulationHost(new FloorScene(3, Content.Base, workers: 1, deck: BaseSpells.StartingDeck, depth: 4));
        using var four = new SimulationHost(new FloorScene(3, Content.Base, workers: 4, deck: BaseSpells.StartingDeck, depth: 4));
        var (a, b) = ((FloorScene)one.Scene, (FloorScene)four.Scene);
        BossTests.IntoBossRoom(one, a);
        BossTests.IntoBossRoom(four, b);
        var (pilotA, pilotB) = (new FloorPilot(kinds: Content.Base.Enemies), new FloorPilot(kinds: Content.Base.Enemies));
        for (var i = 0; i < 900; i++)
        {
            one.Step(pilotA.Next(a.Floor, a.World, a.WizardPosition));
            four.Step(pilotB.Next(b.Floor, b.World, b.WizardPosition));
            if (i % 50 == 0)
            {
                Assert.Equal(one.StateHash(), four.StateHash());
            }
        }

        Assert.Equal(one.StateHash(), four.StateHash());
    }

    private static Entity Boss(World world)
    {
        var found = new List<Entity>();
        world.Query(new QueryDescription().WithAll<Enemy>(), (Entity e, ref Enemy enemy) =>
        {
            if (enemy.Kind == Pharaoh)
            {
                found.Add(e);
            }
        });
        return Assert.Single(found);
    }
}
