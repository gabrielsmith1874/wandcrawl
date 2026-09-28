using Arch.Core;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Enemies;

/// <summary>Gold: dropped as Coins by slain enemies, pulled to the Wizard and kept in its Purse.</summary>
public class GoldTests
{
    [Fact]
    public void A_slain_enemy_drops_its_gold_as_coins_on_open_floor_that_add_up_to_it()
    {
        using var arena = new Arena();
        arena.Run.Register<Coin>();
        var enemy = arena.Spawn(EnemyKind.Chaser, Arena.WallX - 3, 0);
        arena.World.Get<Enemy>(enemy).Gold = (2 * Coin.Most) + 2;
        arena.World.Get<Health>(enemy).Points = 0;

        arena.Step();

        var coins = Coins(arena.World);
        Assert.Equal(3, coins.Count);
        Assert.Equal((2 * Coin.Most) + 2, coins.Sum(c => c.Coin.Value));
        Assert.All(coins, c => Assert.True(Body.Fits(arena.Layer, c.At, 1), $"A Coin lies in a wall at {c.At}."));
    }

    [Fact]
    public void An_enemy_worth_no_gold_drops_no_coin()
    {
        using var arena = new Arena();
        arena.Run.Register<Coin>();
        var enemy = arena.Spawn(EnemyKind.Chaser, 0, 0);
        arena.World.Get<Health>(enemy).Points = 0;

        arena.Step();

        Assert.Empty(Coins(arena.World));
    }

    [Fact]
    public void A_coin_within_pull_drifts_to_the_wizard_and_its_gold_goes_in_the_purse()
    {
        using var run = new Run(1, Content.Base);
        var (wizard, coins) = Collector(run);
        CoinSystem.Lay(run.World, Position.FromCells(CoinSystem.Pull - 1, 0), 3);

        var collected = 0;
        for (var tick = 0; tick < CoinSystem.Pull && Coins(run.World).Count > 0; tick++)
        {
            run.Step(tick, default);
            collected += coins.Collected;
        }

        Assert.Empty(Coins(run.World));
        Assert.Equal(3, collected);
        Assert.Equal(3, run.World.Get<Purse>(wizard).Gold);
    }

    [Fact]
    public void A_coin_beyond_pull_stays_where_it_lies()
    {
        using var run = new Run(1, Content.Base);
        var (wizard, _) = Collector(run);
        var at = Position.FromCells(CoinSystem.Pull + 4, 0);
        CoinSystem.Lay(run.World, at, 3);

        for (var tick = 0; tick < 60; tick++)
        {
            run.Step(tick, default);
        }

        Assert.Equal(at, Assert.Single(Coins(run.World)).At);
        Assert.Equal(0, run.World.Get<Purse>(wizard).Gold);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    public void Every_enemy_of_an_encounter_is_worth_its_kinds_gold(ulong seed)
    {
        using var host = new SimulationHost(new FloorScene(seed, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        EncounterTests.WalkIntoFirstGuardedRoom(host, scene);

        var bodies = new List<Enemy>();
        scene.World.Query(new QueryDescription().WithAll<Enemy>(), (ref Enemy enemy) => bodies.Add(enemy));
        Assert.NotEmpty(bodies);
        Assert.All(bodies, b => Assert.Equal(Content.Base.Enemies[b.Kind].Gold, b.Gold));
        Assert.All(Content.Base.Enemies.All, kind => Assert.True(kind.Gold > 0, $"{kind.Id} drops no gold."));
    }

    [Fact]
    public void Slaying_a_rooms_enemies_leaves_their_gold_which_the_wizard_picks_up_and_keeps()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var room = EncounterTests.WalkIntoFirstGuardedRoom(host, scene);
        host.Run(EncounterSystem.SpawnTicks);
        var worth = scene.Encounters.Roster(room).Sum(k => Content.Base.Enemies[k].Gold);
        scene.World.Query(new QueryDescription().WithAll<Enemy, Health>(), (ref Health health) => health.Points = 0);
        host.Step();

        Assert.Equal(worth, Coins(scene.World).Sum(c => c.Coin.Value));
        var heard = new List<CueEvent>();
        scene.Cues.TakeInto(heard);
        heard.Clear();
        while (Coins(scene.World) is [var (_, at), ..])
        {
            Assert.True(host.Tick < 2000, "The Coins were never picked up.");
            scene.Layer.SetFocus(at.CellX, at.CellY);
            scene.World.Get<Position>(EncounterTests.Wizard(scene.World)) = at;
            host.Step();
            scene.Cues.TakeInto(heard);
        }

        Assert.Equal(worth, scene.Gold);
        Assert.Contains(heard, e => e.Cue == SoundCue.Coin);
    }

    private static (Entity Wizard, CoinSystem Coins) Collector(Run run)
    {
        run.Register<Position>();
        run.Register<Coin>();
        run.Register<Purse>();
        var wizard = run.World.Create(Position.FromCells(0, 0), new Purse(0));
        var coins = new CoinSystem(wizard);
        run.Add(coins);
        return (wizard, coins);
    }

    private static List<(Coin Coin, Position At)> Coins(World world)
    {
        var all = new List<(Coin, Position)>();
        world.Query(CoinSystem.Lying, (ref Coin coin, ref Position at) => all.Add((coin, at)));
        return all;
    }
}
